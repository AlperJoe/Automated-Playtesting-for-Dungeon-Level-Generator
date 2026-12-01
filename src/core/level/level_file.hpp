#pragma once
#include "core/definition/definition.hpp"
#include "core/level/level.hpp"
#include <string>

// Part 2, file source: reads a level drawn as text. Each character is an
// object's symbol from the game definition. A Thing's tile gets the
// definition's default ground under it.

struct LevelLoad {
    Level       level;
    std::string error;   // empty when the level was read
    bool ok() const { return error.empty(); }
};

LevelLoad parse_level(const def::GameDefinition& game, const std::string& text);
LevelLoad load_level_file(const def::GameDefinition& game, const std::string& path);
