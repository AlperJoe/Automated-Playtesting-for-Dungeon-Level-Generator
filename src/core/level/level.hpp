#pragma once
#include "core/definition/definition.hpp"
#include <string>
#include <vector>

// Part 2: the shared map format.
//
// Every tile holds a ground object and at most one thing on top of it. Both
// are indexes into the game definition's objects, or -1 for none. The later
// parts read only Levels, so they do not know whether a level came from a
// file or from a generator.
struct Level {
    int width  = 0;
    int height = 0;
    std::vector<int> ground;   // width * height, row by row
    std::vector<int> thing;    // width * height, row by row

    bool empty() const { return width <= 0 || height <= 0; }
    int  cell(int x, int y) const { return y * width + x; }
    bool inside(int x, int y) const { return x >= 0 && y >= 0 && x < width && y < height; }

    void resize(int w, int h);
    int  count(int object) const;       // tiles where this object is the ground or the thing
    int  find(int object) const;        // first tile with this object, or -1
};

// One character per tile: the thing's symbol, else the ground's symbol, else '-'.
std::string to_text(const def::GameDefinition& game, const Level& level);
