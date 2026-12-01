#pragma once
#include "core/definition/definition.hpp"
#include "core/level/level.hpp"
#include <cstdint>
#include <string>
#include <vector>

// Part 3: plays a game on a level, step by step, with the rules in the game
// definition. It is a game engine without a screen. The designer's play
// preview uses it now, and agents will use it later.
namespace rules {

// How a random range becomes a number.
enum class RandomMode {
    Seeded,     // a random number from the game's own random number generator
    WorstCase,  // the number that is worst for the hero (highest damage, lowest heal)
    Fixed,      // the middle of the range
};

enum class Result { Playing, Won, Lost };

enum class Dir { Up, Down, Left, Right };

// The tool's own random number generator (SplitMix64). It gives the same
// numbers on every platform, unlike the built-in random tools of C++ and C#,
// so the same seed gives the same game in C++ and later in Unity.
struct Rng {
    uint64_t state = 0;
    uint64_t next();
    int range(int lo, int hi);   // lo..hi, both included
};

// Everything that changes during a game. It is small and can be copied:
// copying the state copies the game, random numbers included.
struct State {
    int               hero = -1;       // the hero's tile
    std::vector<int>  stats;           // by the definition's stat order
    std::vector<bool> removed;         // per tile: the thing there is gone
    int               turn = 0;
    Result            result = Result::Playing;
    Rng               rng;
};

struct Event {
    std::string text;
    int         cell = -1;
    int         stat = -1;     // the stat that changed, or -1
    int         change = 0;    // how much it changed
};

struct Settings {
    RandomMode mode = RandomMode::Seeded;
    int        turn_limit = 1000;      // a safety limit so that every game ends
};

// The hero on the start tile, with the stats' start values.
State start(const def::GameDefinition& game, const Level& level, uint64_t seed);

bool can_move(const def::GameDefinition& game, const Level& level, const State& s, Dir d);
std::vector<Dir> legal_moves(const def::GameDefinition& game, const Level& level, const State& s);

// Moves the hero one tile. The "on enter" behaviors of the objects on the new
// tile run in the order written in the definition, then the lose and win
// conditions are checked. Returns what happened; a move that cannot be made
// changes nothing and returns no events.
std::vector<Event> step(const def::GameDefinition& game, const Level& level, State& s, Dir d,
                        const Settings& settings = {});

// Whether a goal condition holds. Win, lose and test goals all use this.
bool condition_true(const def::GameDefinition& game, const Level& level, const State& s,
                    const def::Condition& c);

// A copy whose future random numbers are new. Agents use it, so copying the
// state does not tell them the next damage before it happens.
State with_fresh_randomness(State s, uint64_t seed);

// The number an effect uses, from one of the object's parameters.
int resolve(const def::Param& p, int sign, RandomMode mode, Rng& rng);

}  // namespace rules
