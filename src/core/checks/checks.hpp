#pragma once
#include "core/definition/definition.hpp"
#include "core/level/level.hpp"
#include <string>
#include <vector>

// Part 4: checks whether a level is good enough, using the Goal in the game
// definition. The reasons are kept as data, so the UI can mark tiles on the
// map and the generation loop can count failures per check.

struct CheckResult {
    std::string      id;
    std::string      label;
    bool             ran    = false;   // false when the check is off or needs agents
    bool             passed = true;
    std::string      reason;
    std::vector<int> cells;            // problem tiles, or the path that was measured
    int              value  = -1;      // the measured number, when there is one
};

std::vector<CheckResult> run_checks(const def::GameDefinition& game, const Level& level);

// True when every check that ran has passed.
bool all_passed(const std::vector<CheckResult>& results);

// ── Building blocks, also used by tests ───────────────────────────────────────

// Can the hero stand on this tile? A tile needs ground, and neither its
// ground nor its thing may block movement.
bool walkable(const def::GameDefinition& game, const Level& level, int cell);

// The hero's start tile, or -1.
int start_cell(const def::GameDefinition& game, const Level& level);

// Steps from `from` to every tile, or -1 where it cannot be reached.
std::vector<int> distances(const def::GameDefinition& game, const Level& level, int from);

// The fewest Threat objects the hero must step on to reach any tile in
// `targets`, with the path. Returns -1 when no target can be reached.
int threats_on_way(const def::GameDefinition& game, const Level& level, int from,
                   const std::vector<int>& targets, std::vector<int>* path);

// Tiles holding an object that a win condition of kind OnObject names.
std::vector<int> win_cells(const def::GameDefinition& game, const Level& level);
