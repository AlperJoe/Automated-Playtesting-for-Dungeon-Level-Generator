// Tests for the tool's core: everything except the UI.
// It links only tool_core and the game definitions, so it runs without a window.
//
//   tool_tests                 run all tests; exit code 0 means they all passed
//   tool_tests --write-golden  save the current seed 42 map as the new reference
//
// Only use --write-golden when a change to the map is intended.

#include "core/checks/checks.hpp"
#include "core/checks/generation_loop.hpp"
#include "core/definition/definition.hpp"
#include "core/level/generator_source.hpp"
#include "core/level/level_file.hpp"
#include "core/rules/rules.hpp"
#include "games/games.hpp"
#include "test_games.hpp"

#include <algorithm>
#include <cstdio>
#include <cstdlib>
#include <fstream>
#include <sstream>
#include <string>
#include <vector>

#ifndef SCRIPT_DIR
#define SCRIPT_DIR "scripts"
#endif
#ifndef GOLDEN_DIR
#define GOLDEN_DIR "tests/golden"
#endif
#ifndef LEVEL_DIR
#define LEVEL_DIR "levels"
#endif

namespace {

int g_failures = 0;

#define CHECK(cond)                                                        \
    do {                                                                   \
        if (!(cond)) {                                                     \
            std::printf("  FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond);  \
            ++g_failures;                                                  \
        }                                                                  \
    } while (0)

#define CHECK_EQ(a, b)                                                                 \
    do {                                                                               \
        const auto va = (a);                                                           \
        const auto vb = (b);                                                           \
        if (!(va == vb)) {                                                             \
            std::printf("  FAIL %s:%d: %s == %s (%lld vs %lld)\n", __FILE__, __LINE__, \
                        #a, #b, (long long)va, (long long)vb);                         \
            ++g_failures;                                                              \
        }                                                                              \
    } while (0)

// Reads a text file. Drops '\r', because Git on Windows may add it to every line.
bool read_text(const std::string& path, std::string& out) {
    std::ifstream file(path, std::ios::binary);
    if (!file) return false;
    std::stringstream ss;
    ss << file.rdbuf();
    out.clear();
    for (char c : ss.str())
        if (c != '\r') out += c;
    return true;
}

const CheckResult* find_result(const std::vector<CheckResult>& results, const std::string& id) {
    for (const auto& r : results)
        if (r.id == id) return &r;
    return nullptr;
}

std::string paper_level(int i) {
    return std::string(LEVEL_DIR) + "/minidungeons/map" + std::to_string(i) + ".txt";
}

// What we measured on the 11 paper levels (see the architecture notes).
const int kPaperDistance[11] = {20, 14, 21, 34, 22, 24, 20, 22, 22, 15, 29};
const int kPaperThreats[11]  = {0, 0, 1, 3, 3, 1, 1, 1, 4, 0, 2};

const std::string kGolden = std::string(GOLDEN_DIR) + "/seed42_default.txt";

Level bsp_seed42(std::string* error) {
    const def::GameDefinition game = bsp_test_definition();
    GeneratorSource source;
    if (!source.load(std::string(SCRIPT_DIR) + "/" + game.generator.script)) {
        if (error) *error = source.error();
        return Level{};
    }
    return source.generate(game, 42);
}

// ── Part 1 ────────────────────────────────────────────────────────────────────

void test_definitions_are_valid() {
    std::printf("game definitions are consistent\n");
    for (const auto& game : all_games()) {
        const auto problems = def::validate(game);
        for (const auto& p : problems) std::printf("  %s\n", p.c_str());
        CHECK(problems.empty());
    }
    CHECK(def::validate(bsp_test_definition()).empty());

    // The validator finds mistakes.
    def::GameDefinition broken = minidungeons();
    broken.objects[2].symbol = '.';                       // the wall takes the floor's symbol
    broken.object("monster")->behaviors[0].effects[0].param = "nope";
    CHECK(def::validate(broken).size() == 2);
}

void test_generator_values() {
    std::printf("bound values reach the generator\n");
    const auto values = def::generator_values(minidungeons());
    auto value_of = [&](const char* name) {
        for (const auto& [n, v] : values)
            if (n == name) return v;
        return -1;
    };
    CHECK_EQ(value_of("map_width"), 12);
    CHECK_EQ(value_of("walls_min"), 54);
    CHECK_EQ(value_of("walls_max"), 76);
    CHECK_EQ(value_of("monsters"), 8);
    CHECK_EQ(value_of("treasures"), 7);
    CHECK_EQ(value_of("potions"), 4);
}

// ── Part 2 ────────────────────────────────────────────────────────────────────

// The same seed and params must always give the same map. The BSP test
// definition reads the BSP script, and its map must match the reference saved
// before the tool work.
void test_seed42_matches_golden() {
    std::printf("seed 42 map matches the saved reference\n");
    std::string error;
    const Level level = bsp_seed42(&error);
    if (!error.empty()) std::printf("  %s\n", error.c_str());
    CHECK(!level.empty());
    std::string golden;
    CHECK(read_text(kGolden, golden));
    CHECK(to_text(bsp_test_definition(), level) == golden);
    CHECK(all_passed(run_checks(bsp_test_definition(), level)));
}

void test_paper_levels_load() {
    std::printf("the 11 MiniDungeons paper levels load with the right objects\n");
    const def::GameDefinition game = minidungeons();
    for (int i = 0; i <= 10; ++i) {
        const LevelLoad load = load_level_file(game, paper_level(i));
        if (!load.ok()) std::printf("  map%d: %s\n", i, load.error.c_str());
        CHECK(load.ok());
        const Level& l = load.level;
        CHECK_EQ(l.width, 12);
        CHECK_EQ(l.height, 12);
        CHECK_EQ(l.count(game.object_index("entrance")), 1);
        CHECK_EQ(l.count(game.object_index("exit")), 1);
        CHECK_EQ(l.count(game.object_index("monster")), i == 9 ? 7 : 8);
        CHECK_EQ(l.count(game.object_index("treasure")), 7);
        CHECK_EQ(l.count(game.object_index("potion")), 4);
        // Reading and writing back gives the same text.
        std::string text;
        read_text(paper_level(i), text);
        while (!text.empty() && text.back() == '\n') text.pop_back();
        CHECK(to_text(game, l) == text + "\n");
    }
}

void test_level_file_errors() {
    std::printf("level files with mistakes give clear errors\n");
    const def::GameDefinition game = minidungeons();
    CHECK(parse_level(game, "..#\n.Z#\n").error == "Row 2, column 2: unknown symbol 'Z'.");
    CHECK(!parse_level(game, "...\n..\n").ok());
    CHECK(!parse_level(game, "").ok());
}

void test_minidungeons_generator() {
    std::printf("the MiniDungeons generator follows the definition's limits\n");
    def::GameDefinition game = minidungeons();
    GeneratorSource source;
    CHECK(source.load(std::string(SCRIPT_DIR) + "/" + game.generator.script));
    CHECK(source.unknown_params(game).empty());

    int pass = 0;
    const int n = 200;
    for (int seed = 1; seed <= n; ++seed) {
        const Level level = source.generate(game, (uint64_t)seed);
        CHECK_EQ(level.width, 12);
        CHECK_EQ(level.height, 12);
        const int walls = level.count(game.object_index("wall"));
        CHECK(walls >= 54 && walls <= 76);
        CHECK_EQ(level.count(game.object_index("entrance")), 1);
        CHECK_EQ(level.count(game.object_index("exit")), 1);
        CHECK_EQ(level.count(game.object_index("monster")), 8);
        CHECK_EQ(level.count(game.object_index("treasure")), 7);
        CHECK_EQ(level.count(game.object_index("potion")), 4);
        const auto results = run_checks(game, level);
        CHECK(find_result(results, "connectivity")->passed);   // carving keeps the floor connected
        pass += all_passed(results);
    }
    CHECK(pass >= n * 9 / 10);   // most levels pass the default checks at the first try

    // The designer's values reach the generator.
    game.object("monster")->placement[0].value = 5;
    game.object("map")->properties[0].value = 16;    // width
    game.object("map")->properties[1].value = 10;    // height
    def::Param& walls = game.object("wall")->placement[0];
    walls.random = false;
    walls.value = 60;
    const Level changed = source.generate(game, 7);
    CHECK_EQ(changed.width, 16);
    CHECK_EQ(changed.height, 10);
    CHECK_EQ(changed.count(game.object_index("monster")), 5);
    CHECK_EQ(changed.count(game.object_index("wall")), 60);
}

// ── Part 3 ────────────────────────────────────────────────────────────────────

void test_rules() {
    std::printf("the rules play MiniDungeons step by step\n");
    using rules::Dir;
    def::GameDefinition game = minidungeons();
    const int hp = game.stat_index("hp"), treasures = game.stat_index("treasures");

    // Entrance, monster, treasure, floor, exit in a row, with fixed damage 12.
    const Level row = parse_level(game, "Emr.X\n").level;
    def::Param& damage = game.object("monster")->properties[0];
    damage.random = false;
    damage.value = 12;
    rules::State s = rules::start(game, row, 1);
    CHECK_EQ(s.stats[hp], 40);
    CHECK(!rules::can_move(game, row, s, Dir::Left));          // off the map
    CHECK(rules::step(game, row, s, Dir::Left).empty());
    rules::step(game, row, s, Dir::Right);
    CHECK_EQ(s.stats[hp], 28);
    CHECK(s.removed[row.cell(1, 0)]);                          // the monster is gone
    rules::step(game, row, s, Dir::Right);
    CHECK_EQ(s.stats[treasures], 1);
    rules::step(game, row, s, Dir::Right);
    const auto last = rules::step(game, row, s, Dir::Right);
    CHECK(s.result == rules::Result::Won);
    CHECK_EQ(s.turn, 4);
    CHECK(!last.empty() && last.back().text.rfind("Won", 0) == 0);

    // Walking back over a removed monster does nothing.
    rules::State back = rules::start(game, row, 1);
    rules::step(game, row, back, Dir::Right);
    rules::step(game, row, back, Dir::Left);
    rules::step(game, row, back, Dir::Right);
    CHECK_EQ(back.stats[hp], 28);

    // A potion cannot heal above Max HP.
    const Level potion_first = parse_level(game, "Epm.X\n").level;
    rules::State p = rules::start(game, potion_first, 1);
    rules::step(game, potion_first, p, Dir::Right);
    CHECK_EQ(p.stats[hp], 40);
    rules::step(game, potion_first, p, Dir::Right);
    CHECK_EQ(p.stats[hp], 28);

    // Walls block, and HP 0 loses.
    const Level walled = parse_level(game, "E#X\nm..\n").level;
    game.object("hero")->properties[0].value = 10;             // start HP
    rules::State w = rules::start(game, walled, 1);
    CHECK(!rules::can_move(game, walled, w, Dir::Right));
    CHECK_EQ((int)rules::legal_moves(game, walled, w).size(), 1);
    rules::step(game, walled, w, Dir::Down);
    CHECK(w.result == rules::Result::Lost);
    CHECK(rules::legal_moves(game, walled, w).empty());

    // Random damage: worst case is the highest, the seed decides otherwise.
    game = minidungeons();
    rules::State worst = rules::start(game, row, 1);
    rules::step(game, row, worst, Dir::Right, {rules::RandomMode::WorstCase, 1000});
    CHECK_EQ(worst.stats[hp], 40 - 14);
    rules::State a = rules::start(game, row, 99), b = rules::start(game, row, 99);
    rules::step(game, row, a, Dir::Right);
    rules::step(game, row, b, Dir::Right);
    CHECK_EQ(a.stats[hp], b.stats[hp]);                        // same seed, same game
    CHECK(a.stats[hp] >= 40 - 14 && a.stats[hp] <= 40 - 5);
    int differs = 0;
    for (uint64_t k = 1; k <= 20; ++k) {
        rules::State c = rules::with_fresh_randomness(rules::start(game, row, 99), k);
        rules::step(game, row, c, Dir::Right);
        differs += c.stats[hp] != a.stats[hp];
    }
    CHECK(differs > 0);                                        // a fresh copy rolls new damage

    // The random number generator gives the same numbers everywhere.
    rules::Rng rng{0};
    CHECK(rng.next() == 0xE220A8397B1DCDAFull);
}

// ── Part 4 ────────────────────────────────────────────────────────────────────

void test_checks_on_paper_levels() {
    std::printf("checks on the paper levels give the measured values\n");
    def::GameDefinition game = minidungeons();
    game.check_setting("threats_on_way", "enabled")->value = 1;
    for (int i = 0; i <= 10; ++i) {
        const Level level = load_level_file(game, paper_level(i)).level;
        const auto results = run_checks(game, level);
        const CheckResult* conn = find_result(results, "connectivity");
        const CheckResult* dist = find_result(results, "distance");
        const CheckResult* thr = find_result(results, "threats_on_way");
        CHECK(conn && conn->ran && conn->passed);
        CHECK(dist && dist->ran);
        CHECK(thr && thr->ran);
        if (!dist || !thr) continue;
        CHECK_EQ(dist->value, kPaperDistance[i]);
        CHECK_EQ((int)dist->cells.size(), kPaperDistance[i] + 1);   // the path, start included
        CHECK_EQ(thr->value, kPaperThreats[i]);
        CHECK(dist->passed);                    // every paper level has at least 14 steps
        CHECK(thr->passed);                     // and 0 to 4 monsters on the way
        const CheckResult* surv = find_result(results, "survival");
        CHECK(surv && !surv->ran);              // needs agents
    }
}

void test_checks_fail_with_reasons() {
    std::printf("checks fail with tiles and reasons\n");
    const def::GameDefinition game = minidungeons();
    // The treasure on the right is walled off, and the exit is 2 steps away.
    const Level level = parse_level(game,
        "######\n"
        "#E.X##\n"
        "####r#\n"
        "######\n").level;
    const auto results = run_checks(game, level);
    const CheckResult* conn = find_result(results, "connectivity");
    const CheckResult* dist = find_result(results, "distance");
    CHECK(conn && !conn->passed && conn->cells.size() == 1 && conn->cells[0] == level.cell(4, 2));
    CHECK(dist && !dist->passed && dist->value == 2);
    CHECK(!all_passed(results));
}

void test_generation_loop() {
    std::printf("the generation loop retries, is repeatable, and reports failures\n");
    def::GameDefinition game = minidungeons();
    GeneratorSource source;
    CHECK(source.load(std::string(SCRIPT_DIR) + "/" + game.generator.script));

    const GenerationReport a = generate_until_pass(game, source, 42);
    const GenerationReport b = generate_until_pass(game, source, 42);
    CHECK(a.passed);
    CHECK_EQ(a.seed, b.seed);
    CHECK(to_text(game, a.level) == to_text(game, b.level));
    CHECK(a.seed >= 42 && a.seed < 42 + (uint64_t)a.try_limit);
    CHECK(all_passed(a.results));

    // A seed whose first level fails: the loop moves on to the next seed.
    uint64_t failing = 0;
    for (uint64_t s = 1; s < 200 && failing == 0; ++s)
        if (!all_passed(run_checks(game, source.generate(game, s)))) failing = s;
    CHECK(failing != 0);
    const GenerationReport retry = generate_until_pass(game, source, failing);
    CHECK(retry.passed);
    CHECK(retry.tries >= 2);
    CHECK(retry.seed > failing);
    CHECK(!retry.failures.empty());

    // An impossible limit: every try fails, the first seed's map is shown,
    // and the report names the check with its hint.
    game.check_setting("distance", "min")->value = 60;
    game.generator.try_limit.value = 10;
    const GenerationReport none = generate_until_pass(game, source, 5);
    CHECK(!none.passed);
    CHECK_EQ(none.tries, 10);
    CHECK_EQ(none.seed, (uint64_t)5);
    CHECK(!none.failures.empty());
    CHECK(none.failures[0].id == "distance");
    CHECK_EQ(none.failures[0].count, 10);
    CHECK(!none.failures[0].hint.empty());
}

// The same parts work with a definition that is not MiniDungeons.
void test_other_definition() {
    std::printf("the code works with a definition other than MiniDungeons\n");
    const def::GameDefinition game = bsp_test_definition();
    const LevelLoad load = parse_level(game,
        "#######\n"
        "#@.e.X#\n"
        "#######\n");
    CHECK(load.ok());
    std::vector<int> path;
    const int on_way = threats_on_way(game, load.level, start_cell(game, load.level),
                                      win_cells(game, load.level), &path);
    CHECK_EQ(on_way, 1);
    CHECK_EQ((int)path.size(), 5);
    CHECK(all_passed(run_checks(game, load.level)));
}

// For the programmer: prints sample MiniDungeons levels and their numbers, to
// compare the generator with the paper levels.
int sample_minidungeons(int n, uint64_t first_seed, bool print_maps) {
    const def::GameDefinition game = minidungeons();
    GeneratorSource source;
    if (!source.load(std::string(SCRIPT_DIR) + "/" + game.generator.script)) {
        std::printf("%s\n", source.error().c_str());
        return 1;
    }
    for (const auto& name : source.unknown_params(game))
        std::printf("warning: the script has no param '%s'\n", name.c_str());
    int pass = 0, wall_lo = 1 << 30, wall_hi = 0, dist_lo = 1 << 30, dist_hi = 0, dist_sum = 0;
    int counts_wrong = 0;
    for (int i = 0; i < n; ++i) {
        const Level level = source.generate(game, first_seed + i);
        const auto results = run_checks(game, level);
        pass += all_passed(results);
        const int walls = level.count(game.object_index("wall"));
        wall_lo = std::min(wall_lo, walls);
        wall_hi = std::max(wall_hi, walls);
        if (level.count(game.object_index("monster")) != 8 ||
            level.count(game.object_index("treasure")) != 7 ||
            level.count(game.object_index("potion")) != 4 ||
            level.count(game.object_index("entrance")) != 1 ||
            level.count(game.object_index("exit")) != 1)
            ++counts_wrong;
        const CheckResult* d = find_result(results, "distance");
        if (d && d->value >= 0) {
            dist_lo = std::min(dist_lo, d->value);
            dist_hi = std::max(dist_hi, d->value);
            dist_sum += d->value;
        }
        if (print_maps) {
            std::printf("seed %llu: walls %d, distance %d, %s\n%s\n",
                        (unsigned long long)(first_seed + i), walls, d ? d->value : -1,
                        all_passed(results) ? "passes" : "fails", to_text(game, level).c_str());
        }
    }
    std::printf("%d levels: %d pass all checks, walls %d to %d, distance %d to %d (mean %.1f), "
                "%d with wrong counts\n",
                n, pass, wall_lo, wall_hi, dist_lo, dist_hi, n ? (double)dist_sum / n : 0.0,
                counts_wrong);
    const std::string w = source.warnings();
    if (!w.empty()) std::printf("script warnings:\n%s", w.c_str());
    return 0;
}

}  // namespace

int main(int argc, char** argv) {
    if (argc > 1 && std::string(argv[1]) == "--sample") {
        const int n = argc > 2 ? std::atoi(argv[2]) : 5;
        const uint64_t first = argc > 3 ? std::strtoull(argv[3], nullptr, 10) : 1;
        return sample_minidungeons(n, first, n <= 10);
    }
    if (argc > 1 && std::string(argv[1]) == "--write-golden") {
        std::string error;
        const Level level = bsp_seed42(&error);
        if (level.empty()) {
            std::printf("cannot generate: %s\n", error.c_str());
            return 1;
        }
        std::ofstream out(kGolden, std::ios::binary);
        out << to_text(bsp_test_definition(), level);
        std::printf("wrote %s\n", kGolden.c_str());
        return out ? 0 : 1;
    }

    test_definitions_are_valid();
    test_generator_values();
    test_seed42_matches_golden();
    test_paper_levels_load();
    test_level_file_errors();
    test_minidungeons_generator();
    test_rules();
    test_checks_on_paper_levels();
    test_checks_fail_with_reasons();
    test_generation_loop();
    test_other_definition();

    if (g_failures == 0) {
        std::printf("All tests passed.\n");
        return 0;
    }
    std::printf("%d check(s) failed.\n", g_failures);
    return 1;
}
