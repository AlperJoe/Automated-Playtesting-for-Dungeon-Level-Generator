#pragma once
#include "core/definition/definition.hpp"
#include "core/level/level.hpp"
#include <vector>

// Extra things drawn on top of the map.
struct MapMarks {
    std::vector<int>  bad;        // tiles of a failed check, outlined in red
    std::vector<int>  path;       // a measured path, drawn as small dots
    int               hero = -1;  // the hero's tile in the play preview, or -1
    std::vector<bool> removed;    // things already removed in the play preview
};

// Draws the level into the current ImGui window, inside a box of the given
// height and the full available width. Every object is drawn from its Look
// in the definition, so the map view has no game-specific code. The empty
// border around the level is cropped and the map is centred.
void draw_level(const def::GameDefinition& game, const Level& level, float height,
                const MapMarks& marks);

// One row with the shape and name of every object that stands on a tile.
void draw_legend(const def::GameDefinition& game);
