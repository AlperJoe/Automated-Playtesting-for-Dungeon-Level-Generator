#include "core/rules/rules.hpp"
#include "core/checks/checks.hpp"

#include <algorithm>

namespace rules {

uint64_t Rng::next() {
    uint64_t z = (state += 0x9E3779B97F4A7C15ull);
    z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9ull;
    z = (z ^ (z >> 27)) * 0x94D049BB133111EBull;
    return z ^ (z >> 31);
}

int Rng::range(int lo, int hi) {
    if (hi <= lo) return lo;
    return lo + (int)(next() % (uint64_t)(hi - lo + 1));
}

int resolve(const def::Param& p, int sign, RandomMode mode, Rng& rng) {
    if (p.type != def::ParamType::Amount || !p.random) return p.value;
    switch (mode) {
    case RandomMode::Seeded:    return rng.range(p.lo, p.hi);
    case RandomMode::WorstCase: return sign < 0 ? p.hi : p.lo;
    case RandomMode::Fixed:     return (p.lo + p.hi) / 2;
    }
    return p.value;
}

State start(const def::GameDefinition& game, const Level& level, uint64_t seed) {
    State s;
    s.hero = start_cell(game, level);
    s.removed.assign(level.thing.size(), false);
    s.rng.state = seed;
    for (const auto& stat : game.stats) {
        int v = 0;
        if (!stat.start_param.empty())
            if (const def::Param* p = game.find_param(stat.start_object, stat.start_param)) v = p->value;
        s.stats.push_back(v);
    }
    if (s.hero < 0) s.result = Result::Lost;
    return s;
}

namespace {

int target_cell(const Level& level, int cell, Dir d) {
    int x = cell % level.width, y = cell / level.width;
    switch (d) {
    case Dir::Up:    --y; break;
    case Dir::Down:  ++y; break;
    case Dir::Left:  --x; break;
    case Dir::Right: ++x; break;
    }
    return level.inside(x, y) ? level.cell(x, y) : -1;
}

int stat_limit(const def::GameDefinition& game, const State& s, int stat) {
    const int max = game.stat_index(game.stats[stat].max_stat);
    return max < 0 ? INT32_MAX : s.stats[max];
}

void run_behaviors(const def::GameDefinition& game, State& s, int object, int cell,
                   const Settings& settings, std::vector<Event>& events) {
    if (object < 0) return;
    const def::Object& o = game.objects[object];
    for (const auto& b : o.behaviors) {
        if (b.trigger != def::Trigger::OnEnter) continue;
        for (const auto& e : b.effects) {
            if (e.kind == def::EffectKind::Remove) {
                s.removed[cell] = true;
                continue;
            }
            const int stat = game.stat_index(e.stat);
            const def::Param* p = game.find_param(o.id, e.param);
            if (stat < 0 || !p) continue;
            const int amount = resolve(*p, e.sign, settings.mode, s.rng);
            const int before = s.stats[stat];
            s.stats[stat] = std::min(before + e.sign * amount, stat_limit(game, s, stat));
            const int change = s.stats[stat] - before;
            events.push_back({o.name + ": " + game.stats[stat].label + " " +
                                  (change >= 0 ? "+" : "") + std::to_string(change) + " (now " +
                                  std::to_string(s.stats[stat]) + ")",
                              cell, stat, change});
        }
    }
}

}  // namespace

bool can_move(const def::GameDefinition& game, const Level& level, const State& s, Dir d) {
    if (s.result != Result::Playing || s.hero < 0) return false;
    const int t = target_cell(level, s.hero, d);
    if (t < 0) return false;
    const int g = level.ground[t];
    if (g < 0 || game.objects[g].blocks) return false;
    const int th = level.thing[t];
    return th < 0 || s.removed[t] || !game.objects[th].blocks;
}

std::vector<Dir> legal_moves(const def::GameDefinition& game, const Level& level, const State& s) {
    std::vector<Dir> moves;
    for (Dir d : {Dir::Up, Dir::Down, Dir::Left, Dir::Right})
        if (can_move(game, level, s, d)) moves.push_back(d);
    return moves;
}

bool condition_true(const def::GameDefinition& game, const Level& level, const State& s,
                    const def::Condition& c) {
    switch (c.kind) {
    case def::ConditionKind::OnObject: {
        const int obj = game.object_index(c.object);
        if (obj < 0 || s.hero < 0) return false;
        return level.ground[s.hero] == obj || (level.thing[s.hero] == obj && !s.removed[s.hero]);
    }
    case def::ConditionKind::StatAtMost: {
        const int i = game.stat_index(c.stat);
        return i >= 0 && s.stats[i] <= c.value;
    }
    case def::ConditionKind::StatAtLeast: {
        const int i = game.stat_index(c.stat);
        return i >= 0 && s.stats[i] >= c.value;
    }
    }
    return false;
}

std::vector<Event> step(const def::GameDefinition& game, const Level& level, State& s, Dir d,
                        const Settings& settings) {
    std::vector<Event> events;
    if (!can_move(game, level, s, d)) return events;
    s.hero = target_cell(level, s.hero, d);
    ++s.turn;

    run_behaviors(game, s, level.ground[s.hero], s.hero, settings, events);
    if (!s.removed[s.hero]) run_behaviors(game, s, level.thing[s.hero], s.hero, settings, events);

    for (const auto& c : game.goal.lose)
        if (condition_true(game, level, s, c)) {
            s.result = Result::Lost;
            events.push_back({"Lost: " + c.label, s.hero});
            return events;
        }
    for (const auto& c : game.goal.win)
        if (condition_true(game, level, s, c)) {
            s.result = Result::Won;
            events.push_back({"Won: " + c.label, s.hero});
            return events;
        }
    if (s.turn >= settings.turn_limit) {
        s.result = Result::Lost;
        events.push_back({"Lost: the turn limit was reached.", s.hero});
    }
    return events;
}

State with_fresh_randomness(State s, uint64_t seed) {
    s.rng.state ^= seed * 0x9E3779B97F4A7C15ull + 0x632BE59BD9B4E019ull;
    s.rng.next();
    return s;
}

}  // namespace rules
