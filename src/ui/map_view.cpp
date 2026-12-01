#include "ui/map_view.hpp"
#include "imgui.h"
#include <algorithm>
#include <cmath>

namespace {

const ImU32 kGrid = IM_COL32(45, 52, 72, 255);
const ImU32 kBad  = IM_COL32(229, 83, 75, 255);
const ImU32 kPath = IM_COL32(241, 235, 221, 110);
const ImU32 kHeroRing = IM_COL32(241, 235, 221, 255);

ImU32 color_of(uint32_t rgb, int alpha = 255) {
    return IM_COL32((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF, alpha);
}

// Draws one shape centred on c, with r as its half-size.
void draw_shape(ImDrawList* dl, const def::Look& look, ImVec2 c, float r) {
    const ImU32 col = color_of(look.color);
    switch (look.shape) {
    case def::Shape::Circle:
        dl->AddCircleFilled(c, r, col, 32);
        break;
    case def::Shape::Diamond:
        dl->AddQuadFilled({c.x, c.y - r * 1.1f}, {c.x + r * 1.1f, c.y},
                          {c.x, c.y + r * 1.1f}, {c.x - r * 1.1f, c.y}, col);
        break;
    case def::Shape::Triangle:
        dl->AddTriangleFilled({c.x, c.y - r}, {c.x + r, c.y + r * 0.8f}, {c.x - r, c.y + r * 0.8f}, col);
        break;
    case def::Shape::Square:
        dl->AddRectFilled({c.x - r * 0.7f, c.y - r * 0.7f}, {c.x + r * 0.7f, c.y + r * 0.7f}, col,
                          r * 0.25f);
        break;
    case def::Shape::Fill:
        dl->AddRectFilled({c.x - r, c.y - r}, {c.x + r, c.y + r}, col);
        break;
    case def::Shape::None:
        break;
    }
}

// The smallest box that holds every tile with ground, plus one tile around it.
void content_bounds(const Level& level, int& x0, int& y0, int& x1, int& y1) {
    x0 = level.width; y0 = level.height; x1 = -1; y1 = -1;
    for (int y = 0; y < level.height; ++y)
        for (int x = 0; x < level.width; ++x)
            if (level.ground[level.cell(x, y)] >= 0 || level.thing[level.cell(x, y)] >= 0) {
                x0 = std::min(x0, x); x1 = std::max(x1, x);
                y0 = std::min(y0, y); y1 = std::max(y1, y);
            }
    if (x1 < 0) { x0 = 0; y0 = 0; x1 = level.width - 1; y1 = level.height - 1; return; }
    x0 = std::max(0, x0 - 1); y0 = std::max(0, y0 - 1);
    x1 = std::min(level.width - 1, x1 + 1); y1 = std::min(level.height - 1, y1 + 1);
}

const def::Object* hero_object(const def::GameDefinition& game) {
    for (const auto& o : game.objects)
        if (o.category == def::Category::MainCharacter && o.layer == def::Layer::None) return &o;
    return nullptr;
}

}  // namespace

void draw_level(const def::GameDefinition& game, const Level& level, float height,
                const MapMarks& marks) {
    const ImVec2 start = ImGui::GetCursorScreenPos();
    const float width = ImGui::GetContentRegionAvail().x;
    if (level.empty()) {
        ImGui::TextDisabled("No level yet.");
        ImGui::Dummy(ImVec2(width, height));
        return;
    }

    int x0, y0, x1, y1;
    content_bounds(level, x0, y0, x1, y1);
    const int cols = x1 - x0 + 1, rows = y1 - y0 + 1;
    const float cell = std::max(2.0f, std::floor(std::min(width / cols, height / rows)));
    const ImVec2 origin(std::floor(start.x + (width - cell * cols) * 0.5f),
                        std::floor(start.y + (height - cell * rows) * 0.5f));
    ImDrawList* dl = ImGui::GetWindowDrawList();
    auto tile_min = [&](int i) {
        return ImVec2(origin.x + (i % level.width - x0) * cell, origin.y + (i / level.width - y0) * cell);
    };

    // Ground first, then the measured path, then the things, so the path's
    // dots never cover an object.
    for (int y = y0; y <= y1; ++y) {
        for (int x = x0; x <= x1; ++x) {
            const int i = level.cell(x, y);
            const ImVec2 a = tile_min(i);
            const ImVec2 b(a.x + cell, a.y + cell);
            const int g = level.ground[i];
            if (g < 0) continue;
            const def::Object& o = game.objects[g];
            dl->AddRectFilled(a, b, color_of(o.look.color));
            if (!o.blocks && cell >= 8) {   // a faint grid makes tiles easy to count
                dl->AddLine(ImVec2(b.x - 0.5f, a.y), ImVec2(b.x - 0.5f, b.y), kGrid);
                dl->AddLine(ImVec2(a.x, b.y - 0.5f), ImVec2(b.x, b.y - 0.5f), kGrid);
            }
        }
    }
    for (size_t k = 1; k + 1 < marks.path.size(); ++k) {   // without its two ends
        const ImVec2 a = tile_min(marks.path[k]);
        dl->AddCircleFilled(ImVec2(a.x + cell * 0.5f, a.y + cell * 0.5f), std::max(1.5f, cell * 0.08f),
                            kPath, 12);
    }
    for (int y = y0; y <= y1; ++y) {
        for (int x = x0; x <= x1; ++x) {
            const int i = level.cell(x, y);
            const int t = level.thing[i];
            const bool removed = i < (int)marks.removed.size() && marks.removed[i];
            if (t < 0 || removed) continue;
            const ImVec2 a = tile_min(i);
            draw_shape(dl, game.objects[t].look, ImVec2(a.x + cell * 0.5f, a.y + cell * 0.5f),
                       cell * 0.32f);
        }
    }
    for (int i : marks.bad) {
        const ImVec2 a = tile_min(i);
        dl->AddRect(ImVec2(a.x + 1, a.y + 1), ImVec2(a.x + cell - 1, a.y + cell - 1), kBad,
                    cell * 0.15f, 0, std::max(2.0f, cell * 0.08f));
    }
    if (marks.hero >= 0) {
        const ImVec2 a = tile_min(marks.hero);
        const ImVec2 c(a.x + cell * 0.5f, a.y + cell * 0.5f);
        def::Look look{0xA8F0A0, def::Shape::Circle};
        if (const def::Object* hero = hero_object(game)) look = hero->look;
        dl->AddCircleFilled(c, cell * 0.36f, kHeroRing, 32);
        draw_shape(dl, look, c, cell * 0.28f);
    }

    ImGui::Dummy(ImVec2(width, height));
}

void draw_legend(const def::GameDefinition& game) {
    const float size = ImGui::GetTextLineHeight();
    bool first = true;
    for (const auto& o : game.objects) {
        if (o.layer != def::Layer::Thing) continue;
        if (!first) ImGui::SameLine(0, size * 1.6f);
        first = false;
        const ImVec2 p = ImGui::GetCursorScreenPos();
        draw_shape(ImGui::GetWindowDrawList(), o.look, ImVec2(p.x + size * 0.5f, p.y + size * 0.5f),
                   size * 0.32f);
        ImGui::Dummy(ImVec2(size, size));
        ImGui::SameLine(0, size * 0.4f);
        ImGui::TextDisabled("%s", o.name.c_str());
    }
}
