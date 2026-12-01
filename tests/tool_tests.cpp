// Tests for the tool's core: everything except the UI.
// It links only tool_core and the game definitions, so it runs without a window.
//
//   tool_tests                 run all tests; exit code 0 means they all passed
//   tool_tests --write-golden  save the current seed 42 map as the new reference
//
// Only use --write-golden when a change to the map is intended.

#include "core/checks/checks.hpp"
#include "core/definition/definition.hpp"
#include "core/level/generator_source.hpp"
#include "core/level/level_file.hpp"
#include "games/games.hpp"
#include "test_games.hpp"

#include <cstdio>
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

}  // namespace

int main(int argc, char** argv) {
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
    test_checks_on_paper_levels();
    test_checks_fail_with_reasons();
    test_other_definition();

    if (g_failures == 0) {
        std::printf("All tests passed.\n");
        return 0;
    }
    std::printf("%d check(s) failed.\n", g_failures);
    return 1;
}
