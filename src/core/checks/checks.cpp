#include "core/checks/checks.hpp"

#include <algorithm>
#include <climits>
#include <deque>
#include <queue>

namespace {

const int kDx[] = {1, -1, 0, 0};
const int kDy[] = {0, 0, 1, -1};

template <class F>
void for_each_neighbor(const Level& level, int cell, F f) {
    const int x = cell % level.width, y = cell / level.width;
    for (int d = 0; d < 4; ++d) {
        const int nx = x + kDx[d], ny = y + kDy[d];
        if (level.inside(nx, ny)) f(level.cell(nx, ny));
    }
}

std::vector<int> path_to(const std::vector<int>& parent, int end) {
    std::vector<int> path;
    for (int c = end; c >= 0; c = parent[c]) path.push_back(c);
    std::reverse(path.begin(), path.end());
    return path;
}

std::vector<int> bfs(const def::GameDefinition& game, const Level& level, int from,
                     std::vector<int>* parent) {
    std::vector<int> dist(level.ground.size(), -1);
    if (parent) parent->assign(level.ground.size(), -1);
    if (from < 0 || !walkable(game, level, from)) return dist;
    std::queue<int> open;
    open.push(from);
    dist[from] = 0;
    while (!open.empty()) {
        const int c = open.front();
        open.pop();
        for_each_neighbor(level, c, [&](int n) {
            if (dist[n] >= 0 || !walkable(game, level, n)) return;
            dist[n] = dist[c] + 1;
            if (parent) (*parent)[n] = c;
            open.push(n);
        });
    }
    return dist;
}

std::string plural(int n, const char* one, const char* many) {
    return std::to_string(n) + " " + (n == 1 ? one : many);
}

CheckResult not_run(const def::Check& check, const char* why) {
    CheckResult r;
    r.id = check.id;
    r.label = check.label;
    r.ran = false;
    r.reason = why;
    return r;
}

CheckResult connectivity(const def::GameDefinition& game, const Level& level, const def::Check& check) {
    CheckResult r;
    r.id = check.id;
    r.label = check.label;
    r.ran = true;
    const int start = start_cell(game, level);
    if (start < 0) {
        r.passed = false;
        r.reason = "The map has no start for the hero.";
        return r;
    }
    const std::vector<int> dist = distances(game, level, start);
    for (int i = 0; i < (int)level.thing.size(); ++i)
        if (level.thing[i] >= 0 && dist[i] < 0) r.cells.push_back(i);
    r.value = (int)r.cells.size();
    r.passed = r.cells.empty();
    r.reason = r.passed ? "Every object can be reached."
                        : plural(r.value, "object cannot", "objects cannot") + " be reached.";
    return r;
}

CheckResult distance(const def::GameDefinition& game, const Level& level, const def::Check& check) {
    CheckResult r;
    r.id = check.id;
    r.label = check.label;
    r.ran = true;
    const int min = def::setting(check, "min", 0);
    const int start = start_cell(game, level);
    std::vector<int> parent;
    const std::vector<int> dist = bfs(game, level, start, &parent);
    int best = -1;
    for (int t : win_cells(game, level))
        if (dist[t] >= 0 && (best < 0 || dist[t] < dist[best])) best = t;
    if (best < 0) {
        r.passed = false;
        r.reason = "The goal cannot be reached.";
        return r;
    }
    r.value = dist[best];
    r.cells = path_to(parent, best);
    r.passed = r.value >= min;
    r.reason = "Shortest path: " + plural(r.value, "step", "steps") +
               " (needs at least " + std::to_string(min) + ").";
    return r;
}

CheckResult threats(const def::GameDefinition& game, const Level& level, const def::Check& check) {
    CheckResult r;
    r.id = check.id;
    r.label = check.label;
    r.ran = true;
    const int min = def::setting(check, "min", 0);
    const int max = def::setting(check, "max", INT_MAX);
    r.value = threats_on_way(game, level, start_cell(game, level), win_cells(game, level), &r.cells);
    if (r.value < 0) {
        r.passed = false;
        r.reason = "The goal cannot be reached.";
        return r;
    }
    r.passed = r.value >= min && r.value <= max;
    r.reason = std::to_string(r.value) + " on the way (allowed " + std::to_string(min) + " to " +
               std::to_string(max) + ").";
    return r;
}

}  // namespace

bool walkable(const def::GameDefinition& game, const Level& level, int cell) {
    const int g = level.ground[cell];
    if (g < 0 || game.objects[g].blocks) return false;
    const int t = level.thing[cell];
    return t < 0 || !game.objects[t].blocks;
}

int start_cell(const def::GameDefinition& game, const Level& level) {
    return level.find(game.hero_start_object());
}

std::vector<int> distances(const def::GameDefinition& game, const Level& level, int from) {
    return bfs(game, level, from, nullptr);
}

std::vector<int> win_cells(const def::GameDefinition& game, const Level& level) {
    std::vector<int> cells;
    for (const auto& c : game.goal.win) {
        if (c.kind != def::ConditionKind::OnObject) continue;
        const int obj = game.object_index(c.object);
        for (int i = 0; i < (int)level.ground.size(); ++i)
            if (obj >= 0 && (level.ground[i] == obj || level.thing[i] == obj)) cells.push_back(i);
    }
    return cells;
}

int threats_on_way(const def::GameDefinition& game, const Level& level, int from,
                   const std::vector<int>& targets, std::vector<int>* path) {
    if (path) path->clear();
    if (from < 0 || !walkable(game, level, from)) return -1;
    auto cost_of = [&](int cell) {
        const int t = level.thing[cell];
        return (t >= 0 && game.objects[t].category == def::Category::Threat) ? 1 : 0;
    };
    // 0-1 breadth-first search: stepping on a Threat costs 1, anything else 0.
    std::vector<int> cost(level.ground.size(), INT_MAX), parent(level.ground.size(), -1);
    std::deque<int> open;
    cost[from] = 0;
    open.push_back(from);
    while (!open.empty()) {
        const int c = open.front();
        open.pop_front();
        for_each_neighbor(level, c, [&](int n) {
            if (!walkable(game, level, n)) return;
            const int w = cost_of(n);
            if (cost[c] + w >= cost[n]) return;
            cost[n] = cost[c] + w;
            parent[n] = c;
            if (w == 0) open.push_front(n);
            else open.push_back(n);
        });
    }
    int best = -1;
    for (int t : targets)
        if (cost[t] != INT_MAX && (best < 0 || cost[t] < cost[best])) best = t;
    if (best < 0) return -1;
    if (path) *path = path_to(parent, best);
    return cost[best];
}

std::vector<CheckResult> run_checks(const def::GameDefinition& game, const Level& level) {
    std::vector<CheckResult> results;
    for (const auto& check : game.goal.checks) {
        if (check.needs_agents) {
            results.push_back(not_run(check, "Comes with agents."));
            continue;
        }
        if (def::setting(check, "enabled", 1) == 0) {
            results.push_back(not_run(check, "Off."));
            continue;
        }
        switch (check.kind) {
        case def::CheckKind::Connectivity: results.push_back(connectivity(game, level, check)); break;
        case def::CheckKind::Distance:     results.push_back(distance(game, level, check)); break;
        case def::CheckKind::ThreatsOnWay: results.push_back(threats(game, level, check)); break;
        case def::CheckKind::Survival:
        case def::CheckKind::TestGoals:    results.push_back(not_run(check, "Comes with agents.")); break;
        }
    }
    return results;
}

bool all_passed(const std::vector<CheckResult>& results) {
    for (const auto& r : results)
        if (r.ran && !r.passed) return false;
    return true;
}
