// LevelScript bridge: the C functions of ls_bridge.h, over LevelScript's C++
// API. Unity loads this library and calls these functions from C#.
//
// It does the same work as GeneratorSource::load and the first half of
// GeneratorSource::generate, and stops before anything game-specific: turning
// tags into objects is the C# side's job.

#include "ls_bridge.h"

#include "ls.hpp"
#include "parser.hpp"   // LevelScript's parser, used only to list the params

#include <algorithm>
#include <filesystem>
#include <fstream>
#include <memory>
#include <sstream>
#include <string>
#include <utility>
#include <vector>

namespace fs = std::filesystem;

struct lsb_generator {
    std::string               error;
    std::string               compile_warnings;
    std::shared_ptr<std::string> run_warnings;   // filled by LevelScript during runs
    ls::generator             gen;
    int                       entry = -1;
    std::vector<std::string>  params;            // settable params, in script order
    ls::level                 last;              // the last generated level
    std::string               text;              // backing store for returned strings
};

namespace {

bool read_file(const fs::path& path, std::string& out) {
    std::ifstream file(path, std::ios::binary);
    if (!file) return false;
    std::ostringstream text;
    text << file.rdbuf();
    out = text.str();
    return true;
}

void load_into(lsb_generator& g, const char* script_path) {
    if (!script_path) {
        g.error = "No script path was given.";
        return;
    }
    const std::string path = script_path;
    std::string source;
    if (!read_file(path, source)) {
        g.error = "Cannot open " + path;
        return;
    }

    // Module names are paths relative to the script's folder, so a `use`
    // inside the script is resolved from there.
    const fs::path root = fs::path(path).parent_path();
    const std::string name = fs::path(path).filename().generic_string();
    ls::resolver resolve = [root](const std::string& use_path, const std::string& from)
        -> std::optional<ls::module_source> {
        fs::path rel = (fs::path(from).parent_path() / use_path).lexically_normal();
        std::string text;
        if (!read_file(root / rel, text)) return std::nullopt;
        return ls::module_source{rel.generic_string(), text};
    };

    // The generator keeps this handler and also calls it during runs.
    auto sink = std::make_shared<std::string>();
    ls::generator gen = ls::generator::compile(source, name, resolve,
        [sink](const std::string& w) { *sink += w + "\n"; });
    if (!gen) {
        g.error = gen.error();
        return;
    }

    // The public API has no param list, so read it from the parsed file.
    // Derived params cannot be set from outside, so they are left out.
    ls::diagnostics diags;
    if (auto ast = ls::parse(source, name, diags))
        for (const auto& p : ast->params)
            if (!p.is_derived) g.params.push_back(p.name.text);

    g.gen = std::move(gen);
    g.entry = g.gen.sequence("main");
    if (g.entry < 0 && g.gen.sequence_count() > 0) g.entry = 0;
    if (g.entry < 0) g.error = "The script has no sequence to run.";
    g.compile_warnings = *sink;
    sink->clear();
    g.run_warnings = sink;
}

}  // namespace

extern "C" {

int lsb_version(void) { return LSB_VERSION; }

lsb_generator* lsb_load(const char* script_path) {
    lsb_generator* g = nullptr;
    try {
        g = new lsb_generator();
        load_into(*g, script_path);
    } catch (const std::exception& e) {
        if (g) g->error = std::string("LevelScript failed while loading: ") + e.what();
    } catch (...) {
        if (g) g->error = "LevelScript failed while loading.";
    }
    return g;
}

void lsb_free(lsb_generator* g) { delete g; }

const char* lsb_error(const lsb_generator* g) {
    return g ? g->error.c_str() : "No generator.";
}

const char* lsb_warnings(const lsb_generator* g) {
    if (!g) return "";
    auto& self = const_cast<lsb_generator&>(*g);
    self.text = g->compile_warnings + (g->run_warnings ? *g->run_warnings : std::string());
    return self.text.c_str();
}

int lsb_param_count(const lsb_generator* g) { return g ? (int)g->params.size() : 0; }

const char* lsb_param_name(const lsb_generator* g, int index) {
    if (!g || index < 0 || index >= (int)g->params.size()) return "";
    return g->params[index].c_str();
}

int lsb_tag(const lsb_generator* g, const char* qualified_name) {
    if (!g || !qualified_name || !g->error.empty()) return 0;
    try {
        return g->gen.tag(qualified_name);
    } catch (...) {
        return 0;
    }
}

int lsb_generate(lsb_generator* g, uint64_t seed, const char* const* names, const int* values,
                 int count) {
    if (!g || g->entry < 0 || !g->error.empty()) return 0;
    try {
        std::vector<std::pair<std::string, int>> set;
        for (int i = 0; i < count && names && values; ++i) {
            if (!names[i]) continue;
            const std::string name = names[i];
            if (std::find(g->params.begin(), g->params.end(), name) != g->params.end())
                set.emplace_back(name, values[i]);
        }
        if (g->run_warnings) g->run_warnings->clear();
        g->last = g->gen.generate(g->entry, seed, set);
        return 1;
    } catch (const std::exception& e) {
        g->last = ls::level();
        if (g->run_warnings) *g->run_warnings += std::string("LevelScript failed: ") + e.what() + "\n";
        return 0;
    } catch (...) {
        g->last = ls::level();
        return 0;
    }
}

int lsb_width(const lsb_generator* g) { return g ? g->last.width() : 0; }
int lsb_height(const lsb_generator* g) { return g ? g->last.height() : 0; }

int lsb_read_grid(const lsb_generator* g, const char* layer, int* out, int out_len) {
    if (!g || !layer) return -1;
    try {
        const ls::grid grid = g->last[layer];
        if (grid.name().empty()) return -1;
        const int w = g->last.width(), h = g->last.height();
        const int n = out ? std::min(out_len, w * h) : 0;
        const bool numbers = grid.is_number();
        for (int i = 0; i < n; ++i) {
            const int x = i % w, y = i / w;
            out[i] = numbers ? grid.at(x, y) : (grid.is_empty(x, y) ? 0 : grid.at(x, y));
        }
        return n;
    } catch (...) {
        return -1;
    }
}

}  // extern "C"
