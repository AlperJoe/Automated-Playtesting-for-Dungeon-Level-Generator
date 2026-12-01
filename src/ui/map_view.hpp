#pragma once
#include "core/definition/definition.hpp"
#include "core/level/level.hpp"
#include "imgui.h"
#include <string>
#include <vector>

// A short text that rises from a tile and fades, for example "-11 HP".
struct MapPopup {
    int         cell = -1;
    std::string text;
    ImU32       color = 0;
    float       age = 0.0f;   // 0 when it appears, 1 when it is gone
};

// Extra things drawn on top of the map.
struct MapMarks {
    std::vector<int>      bad;              // tiles of a failed check, outlined in red
    std::vector<int>      path;             // a measured path, drawn as small dots
    int                   highlight = -1;   // an object whose tiles light up, or -1
    int                   hero = -1;        // the hero's tile in the play preview, or -1
    std::vector<bool>     removed;          // things already removed in the play preview
    std::vector<MapPopup> popups;
};

// Draws the level into the current ImGui window, inside a box of the given
// height and the full available width. Every object is drawn from its Look
// in the definition, so the map view has no game-specific code. The empty
// border around the level is cropped and the map is centred.
void draw_level(const def::GameDefinition& game, const Level& level, float height,
                const MapMarks& marks);

// One object's icon, centred on c with half-size r. The panel uses the same
// icons as the map, so the two read as one language.
void draw_object_icon(ImDrawList* dl, const def::Look& look, ImVec2 c, float r, int alpha = 255);
