#pragma once
#include "core/definition/definition.hpp"
#include "core/level/level.hpp"
#include "ls.hpp"
#include <cstdint>
#include <memory>
#include <string>
#include <vector>

// Part 2, generator source: runs a LevelScript script and turns its output
// into a Level. Which tag becomes which object, and which definition value
// sets which script parameter, both come from the game definition. This is
// the only place in the tool that uses LevelScript.
class GeneratorSource {
public:
    // (Re)reads the script. On a compile error the previous version stays
    // usable and error() says what went wrong.
    bool load(const std::string& path);

    // Generates a level for this game and seed. The definition's bound values
    // are passed to the script's params of the same name.
    Level generate(const def::GameDefinition& game, uint64_t seed) const;

    bool ready() const { return entry_ >= 0; }
    const std::string& path() const  { return path_; }
    const std::string& error() const { return error_; }
    std::string warnings() const;              // from the last compile and the last run
    const std::vector<std::string>& script_params() const { return params_; }

    // Bound definition values that the script has no param for. These are
    // mistakes of the programmer and are worth showing.
    std::vector<std::string> unknown_params(const def::GameDefinition& game) const;

private:
    std::string path_;
    std::string error_;
    std::string compile_warnings_;
    std::shared_ptr<std::string> run_warnings_;
    ls::generator gen_;
    int entry_ = -1;
    std::vector<std::string> params_;          // param names the script declares
};
