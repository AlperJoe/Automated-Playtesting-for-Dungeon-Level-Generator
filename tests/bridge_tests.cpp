// Tests for the LevelScript bridge (the library Unity loads).
//
// The main test: the bridge must give exactly the same levels as the C++
// tool's GeneratorSource, for many seeds and for both scripts. The C# side
// does the same tag-to-object mapping as GeneratorSource, so if this test
// passes, the only place left where the two tools can differ is the C# code.
//
//   bridge_tests    exit code 0 means all tests passed

#include "ls_bridge.h"

#include "core/definition/definition.hpp"
#include "core/level/generator_source.hpp"
#include "games/games.hpp"
#include "test_games.hpp"

#include <algorithm>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>

#ifndef SCRIPT_DIR
#define SCRIPT_DIR "scripts"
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

const std::string kScripts = SCRIPT_DIR;

// The level the bridge gives, turned into objects the same way as
// GeneratorSource::generate does it. The C# GeneratorSource does the same.
Level bridge_level(lsb_generator* g, const def::GameDefinition& game, uint64_t seed) {
    std::vector<std::string> names;
    std::vector<int> values;
    for (const auto& [name, value] : def::generator_values(game)) {
        names.push_back(name);
        values.push_back(value);
    }
    std::vector<const char*> name_ptrs;
    for (const auto& n : names) name_ptrs.push_back(n.c_str());

    Level level;
    if (!lsb_generate(g, seed, name_ptrs.data(), values.data(), (int)values.size())) return level;
    level.resize(lsb_width(g), lsb_height(g));

    struct Match { int object; int mask; };
    std::vector<Match> grounds, things;
    for (int i = 0; i < (int)game.objects.size(); ++i) {
        const auto& o = game.objects[i];
        int mask = 0;
        for (const auto& t : o.generator_tags) mask |= lsb_tag(g, t.c_str());
        if (mask == 0) continue;
        if (o.layer == def::Layer::Ground) grounds.push_back({i, mask});
        if (o.layer == def::Layer::Thing) things.push_back({i, mask});
    }
    const int n = level.width * level.height;
    std::vector<int> geo(n, 0), ents(n, 0);
    CHECK(lsb_read_grid(g, game.generator.ground_grid.c_str(), geo.data(), n) == n);
    CHECK(lsb_read_grid(g, game.generator.thing_grid.c_str(), ents.data(), n) == n);
    for (int i = 0; i < n; ++i) {
        for (const auto& m : grounds)
            if (geo[i] & m.mask) { level.ground[i] = m.object; break; }
        for (const auto& m : things)
            if (ents[i] & m.mask) { level.thing[i] = m.object; break; }
    }
    return level;
}

void test_version_and_bad_input() {
    std::printf("the bridge reports its version and survives bad input\n");
    CHECK(lsb_version() == LSB_VERSION);

    // A NULL handle reads as empty everywhere.
    CHECK(std::string(lsb_error(nullptr)) != "");
    CHECK(std::string(lsb_warnings(nullptr)) == "");
    CHECK(lsb_param_count(nullptr) == 0);
    CHECK(std::string(lsb_param_name(nullptr, 0)) == "");
    CHECK(lsb_tag(nullptr, "level.wall") == 0);
    CHECK(lsb_generate(nullptr, 1, nullptr, nullptr, 0) == 0);
    CHECK(lsb_width(nullptr) == 0);
    CHECK(lsb_read_grid(nullptr, "level", nullptr, 0) == -1);
    lsb_free(nullptr);

    // A missing file gives a handle with an error that cannot generate.
    lsb_generator* g = lsb_load((kScripts + "/no_such_script.lvs").c_str());
    CHECK(g != nullptr);
    CHECK(std::string(lsb_error(g)).find("Cannot open") != std::string::npos);
    CHECK(lsb_generate(g, 1, nullptr, nullptr, 0) == 0);
    CHECK(lsb_width(g) == 0);
    CHECK(lsb_read_grid(g, "level", nullptr, 0) == -1);
    lsb_free(g);

    g = lsb_load(nullptr);
    CHECK(std::string(lsb_error(g)) != "");
    lsb_free(g);

    // A script with a mistake gives LevelScript's error message.
    const auto bad = std::filesystem::temp_directory_path() / "lsb_bad_script.lvs";
    std::ofstream(bad) << "this is not levelscript {\n";
    g = lsb_load(bad.string().c_str());
    CHECK(std::string(lsb_error(g)) != "");
    CHECK(lsb_generate(g, 1, nullptr, nullptr, 0) == 0);
    lsb_free(g);
    std::filesystem::remove(bad);
}

void test_params_tags_and_grids() {
    std::printf("the bridge lists params, finds tags and copies grids\n");
    const def::GameDefinition game = minidungeons();
    GeneratorSource source;
    CHECK(source.load(kScripts + "/" + game.generator.script));
    lsb_generator* g = lsb_load((kScripts + "/" + game.generator.script).c_str());
    CHECK(std::string(lsb_error(g)) == "");

    std::vector<std::string> params;
    for (int i = 0; i < lsb_param_count(g); ++i) params.push_back(lsb_param_name(g, i));
    CHECK(params == source.script_params());
    CHECK(std::string(lsb_param_name(g, -1)) == "");
    CHECK(std::string(lsb_param_name(g, 999)) == "");

    CHECK(lsb_tag(g, "level.wall") != 0);
    CHECK(lsb_tag(g, "level.no_such_tag") == 0);
    CHECK(lsb_tag(g, "no_such_tagset.wall") == 0);
    // "solid" is wall or edge, so its mask holds both of their bits.
    CHECK(lsb_tag(g, "level.solid") == (lsb_tag(g, "level.wall") | lsb_tag(g, "level.edge")));

    CHECK(lsb_generate(g, 42, nullptr, nullptr, 0) == 1);
    const int w = lsb_width(g), h = lsb_height(g);
    CHECK(w > 0 && h > 0);
    CHECK(lsb_read_grid(g, "no_such_layer", nullptr, 0) == -1);

    // It never writes more cells than it was given room for.
    std::vector<int> small(5, 12345);
    CHECK(lsb_read_grid(g, "level", small.data(), 3) == 3);
    CHECK(small[3] == 12345 && small[4] == 12345);

    // A number layer gives numbers: the entrance is 0 steps from itself.
    std::vector<int> dist(w * h, -7);
    CHECK(lsb_read_grid(g, "dist", dist.data(), w * h) == w * h);
    bool has_zero = false;
    for (int d : dist) has_zero |= d == 0;
    CHECK(has_zero);
    lsb_free(g);
}

// The important test: the same levels as GeneratorSource.
void same_levels(const def::GameDefinition& game, int seeds) {
    GeneratorSource source;
    CHECK(source.load(kScripts + "/" + game.generator.script));
    lsb_generator* g = lsb_load((kScripts + "/" + game.generator.script).c_str());
    CHECK(std::string(lsb_error(g)) == "");
    int different = 0;
    for (int seed = 1; seed <= seeds; ++seed) {
        const Level a = source.generate(game, (uint64_t)seed);
        const Level b = bridge_level(g, game, (uint64_t)seed);
        if (a.width != b.width || a.height != b.height || a.ground != b.ground || a.thing != b.thing) {
            if (different == 0) std::printf("  first different seed: %d\n", seed);
            ++different;
        }
    }
    CHECK(different == 0);
    lsb_free(g);
}

void test_same_levels_as_generator_source() {
    std::printf("the bridge gives the same levels as GeneratorSource\n");
    def::GameDefinition game = minidungeons();
    same_levels(game, 200);

    // Changed designer values must reach the script the same way.
    for (auto& o : game.objects)
        for (auto& p : o.placement)
            if (p.id == "count" && p.editable) p.value = std::min(p.max, p.value + 3);
    same_levels(game, 50);

    same_levels(bsp_test_definition(), 50);
}

void test_warnings_are_per_run() {
    std::printf("run warnings are cleared at the start of each run\n");
    lsb_generator* g = lsb_load((kScripts + "/minidungeons.lvs").c_str());
    CHECK(lsb_generate(g, 7, nullptr, nullptr, 0) == 1);
    const std::string first = lsb_warnings(g);
    CHECK(lsb_generate(g, 7, nullptr, nullptr, 0) == 1);
    CHECK(std::string(lsb_warnings(g)) == first);   // the same run gives the same warnings, not twice as many
    lsb_free(g);
}

}  // namespace

int main() {
    test_version_and_bad_input();
    test_params_tags_and_grids();
    test_same_levels_as_generator_source();
    test_warnings_are_per_run();
    if (g_failures == 0) std::printf("All bridge tests passed.\n");
    else std::printf("%d bridge check(s) failed.\n", g_failures);
    return g_failures == 0 ? 0 : 1;
}
