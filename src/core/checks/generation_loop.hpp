#pragma once
#include "core/checks/checks.hpp"
#include "core/definition/definition.hpp"
#include "core/level/generator_source.hpp"
#include "core/level/level.hpp"
#include <cstdint>
#include <string>
#include <vector>

// Part 4, the main loop: generate a level, check it, and generate again until
// a level passes or the try limit is reached.

struct CheckFailures {
    std::string id;
    std::string label;
    std::string hint;    // what to change, written in the definition
    int         count = 0;   // in how many tries this check failed
};

struct GenerationReport {
    Level                      level;
    std::vector<CheckResult>   results;       // the checks of `level`
    uint64_t                   seed = 0;      // the seed that made `level`
    int                        tries = 0;
    int                        try_limit = 0;
    bool                       passed = false;
    std::vector<CheckFailures> failures;      // checks that failed at least once, most first
};

// Tries seed, seed+1, seed+2 ... and returns the first level that passes all
// checks. If none passes within the definition's try limit, it returns the
// level of the first seed, so the designer sees the map they asked for, with
// its problems. The same seed always gives the same report.
GenerationReport generate_until_pass(const def::GameDefinition& game,
                                     const GeneratorSource& source, uint64_t seed);

// The same report for a ready-made level: one try, no loop.
GenerationReport check_level(const def::GameDefinition& game, const Level& level);
