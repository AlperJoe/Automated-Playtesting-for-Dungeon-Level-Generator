// Tests for the tool's core: everything except the UI.
// It links only tool_core, so it runs without a window.
//
//   tool_tests                 run all tests; exit code 0 means they all passed
//   tool_tests --write-golden  save the current seed 42 map as the new reference
//
// Only use --write-golden when a change to the map is intended.

#include "core/checks/level_check.hpp"
#include "core/level/level_source.hpp"

#include <cstdio>
#include <fstream>
#include <sstream>
#include <string>
#include <vector>

#ifndef DEFAULT_SCRIPT
#define DEFAULT_SCRIPT "scripts/roguelike.lvs"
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

std::vector<std::string> split_lines(const std::string& text) {
    std::vector<std::string> lines;
    std::stringstream ss(text);
    std::string line;
    while (std::getline(ss, line))
        if (!line.empty()) lines.push_back(line);
    return lines;
}

// One character per cell. An entity is shown instead of the tile under it.
std::string to_text(const Map& map) {
    std::string text;
    for (int y = 0; y < map.height; ++y) {
        for (int x = 0; x < map.width; ++x) {
            char c = '-';
            switch (map.tile(x, y)) {
            case Tile::Empty: c = '-'; break;
            case Tile::Floor: c = '.'; break;
            case Tile::Wall:  c = '#'; break;
            case Tile::Door:  c = '+'; break;
            }
            switch (map.entity(x, y)) {
            case Entity::None:   break;
            case Entity::Spawn:  c = 's'; break;
            case Entity::Exit:   c = 'X'; break;
            case Entity::Player: c = '@'; break;
            case Entity::Enemy:  c = 'e'; break;
            case Entity::Item:   c = 'i'; break;
            }
            text += c;
        }
        text += '\n';
    }
    return text;
}

// The generator with the script's default params, as the tool starts.
Map default_map(uint32_t seed) {
    LevelSource source;
    if (!source.load(DEFAULT_SCRIPT)) {
        std::printf("  cannot load %s: %s\n", DEFAULT_SCRIPT, source.error().c_str());
        return Map{};
    }
    return source.generate(seed);
}

const std::string kGolden = std::string(GOLDEN_DIR) + "/seed42_default.txt";

// The same seed and params must always give the same map. This guards every
// change to the code against changing the generator's output by accident.
void test_seed42_matches_golden() {
    std::printf("seed 42 map matches the saved reference\n");
    const Map map = default_map(42);
    CHECK(!map.empty());
    std::string golden;
    CHECK(read_text(kGolden, golden));
    CHECK(to_text(map) == golden);
    CHECK(check_level(map).playable());
}

// The MiniDungeons maps from Liapis et al. (2015): 12x12, one entrance, one exit.
void test_minidungeons_maps() {
    std::printf("MiniDungeons maps have the expected shape\n");
    for (int i = 0; i <= 10; ++i) {
        const std::string path =
            std::string(LEVEL_DIR) + "/minidungeons/map" + std::to_string(i) + ".txt";
        std::string text;
        if (!read_text(path, text)) {
            std::printf("  cannot read %s\n", path.c_str());
            ++g_failures;
            continue;
        }
        const std::vector<std::string> rows = split_lines(text);
        int entrances = 0, exits = 0, unknown = 0;
        bool all_12_wide = true;
        for (const std::string& row : rows) {
            if (row.size() != 12) all_12_wide = false;
            for (char c : row) {
                if (c == 'E') ++entrances;
                else if (c == 'X') ++exits;
                else if (std::string("#.mrp").find(c) == std::string::npos) ++unknown;
            }
        }
        CHECK(rows.size() == 12);
        CHECK(all_12_wide);
        CHECK(entrances == 1);
        CHECK(exits == 1);
        CHECK(unknown == 0);
    }
}

}  // namespace

int main(int argc, char** argv) {
    if (argc > 1 && std::string(argv[1]) == "--write-golden") {
        std::ofstream out(kGolden, std::ios::binary);
        out << to_text(default_map(42));
        std::printf("wrote %s\n", kGolden.c_str());
        return out ? 0 : 1;
    }

    test_seed42_matches_golden();
    test_minidungeons_maps();

    if (g_failures == 0) {
        std::printf("All tests passed.\n");
        return 0;
    }
    std::printf("%d check(s) failed.\n", g_failures);
    return 1;
}
