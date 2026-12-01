#include "core/level/generator_source.hpp"
#include "parser.hpp"   // LevelScript's parser, used only to list the params

#include <algorithm>
#include <filesystem>
#include <fstream>
#include <sstream>

namespace fs = std::filesystem;

namespace {

bool read_file(const fs::path& path, std::string& out) {
    std::ifstream file(path, std::ios::binary);
    if (!file) return false;
    std::ostringstream text;
    text << file.rdbuf();
    out = text.str();
    return true;
}

}  // namespace

bool GeneratorSource::load(const std::string& path) {
    path_ = path;
    std::string source;
    if (!read_file(path, source)) {
        error_ = "Cannot open " + path;
        return false;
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
        error_ = gen.error();   // keep the previous generator
        return false;
    }

    // The public API has no param list, so read it from the parsed file.
    // Derived params cannot be set from outside, so they are left out.
    std::vector<std::string> params;
    ls::diagnostics diags;
    if (auto ast = ls::parse(source, name, diags))
        for (const auto& p : ast->params)
            if (!p.is_derived) params.push_back(p.name.text);

    gen_ = std::move(gen);
    entry_ = gen_.sequence("main");
    if (entry_ < 0 && gen_.sequence_count() > 0) entry_ = 0;
    params_ = std::move(params);
    error_.clear();
    compile_warnings_ = *sink;
    sink->clear();
    run_warnings_ = sink;
    return true;
}

std::string GeneratorSource::warnings() const {
    return compile_warnings_ + (run_warnings_ ? *run_warnings_ : std::string());
}

std::vector<std::string> GeneratorSource::unknown_params(const def::GameDefinition& game) const {
    std::vector<std::string> unknown;
    for (const auto& [name, value] : def::generator_values(game))
        if (std::find(params_.begin(), params_.end(), name) == params_.end())
            unknown.push_back(name);
    return unknown;
}

Level GeneratorSource::generate(const def::GameDefinition& game, uint64_t seed) const {
    Level level;
    if (!ready()) return level;
    if (run_warnings_) run_warnings_->clear();

    std::vector<std::pair<std::string, int>> values;
    for (const auto& [name, value] : def::generator_values(game))
        if (std::find(params_.begin(), params_.end(), name) != params_.end())
            values.emplace_back(name, value);

    const ls::level out = gen_.generate(entry_, seed, values);
    level.resize(out.width(), out.height());

    // Each object's tags as one mask, in definition order.
    struct Match { int object; int mask; };
    std::vector<Match> grounds, things;
    for (int i = 0; i < (int)game.objects.size(); ++i) {
        const auto& o = game.objects[i];
        int mask = 0;
        for (const auto& t : o.generator_tags) mask |= gen_.tag(t);
        if (mask == 0) continue;
        if (o.layer == def::Layer::Ground) grounds.push_back({i, mask});
        if (o.layer == def::Layer::Thing) things.push_back({i, mask});
    }

    const ls::grid geo = out[game.generator.ground_grid];
    const ls::grid ents = out[game.generator.thing_grid];
    for (int y = 0; y < level.height; ++y) {
        for (int x = 0; x < level.width; ++x) {
            const int i = level.cell(x, y);
            for (const auto& m : grounds)
                if (geo.has(x, y, m.mask)) { level.ground[i] = m.object; break; }
            for (const auto& m : things)
                if (ents.has(x, y, m.mask)) { level.thing[i] = m.object; break; }
        }
    }
    return level;
}
