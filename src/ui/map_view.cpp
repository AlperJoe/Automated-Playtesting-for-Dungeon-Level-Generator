#include "ui/map_view.hpp"
#include "ui/ui_style.hpp"
#include <algorithm>
#include <cmath>

namespace {

const ImU32 kGrid      = IM_COL32(45, 52, 72, 255);
const ImU32 kBad       = IM_COL32(229, 83, 75, 255);
const ImU32 kPath      = IM_COL32(241, 235, 221, 150);
const ImU32 kHeroRing  = IM_COL32(241, 235, 221, 255);
const ImU32 kDim       = IM_COL32(18, 22, 31, 150);

ImU32 color_of(uint32_t rgb, int alpha = 255) {
    return IM_COL32((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF, alpha);
}

// The smallest box that holds every tile with content, plus one tile around it.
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

void draw_object_icon(ImDrawList* dl, const def::Look& look, ImVec2 c, float r, int alpha) {
    const ImU32 col = color_of(look.color, alpha);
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
        dl->AddRectFilled({c.x - r * 0.75f, c.y - r * 0.75f}, {c.x + r * 0.75f, c.y + r * 0.75f}, col,
                          r * 0.25f);
        break;
    case def::Shape::Fill: {
        // A tile: a rounded square. A very dark tile gets diagonal lines, the
        // usual drawing sign for solid matter, so it does not look like an
        // empty checkbox.
        dl->AddRectFilled({c.x - r, c.y - r}, {c.x + r, c.y + r}, col, r * 0.3f);
        const unsigned lum = ((look.color >> 16) & 0xFF) + ((look.color >> 8) & 0xFF) + (look.color & 0xFF);
        if (lum < 120) {
            const ImU32 line = IM_COL32(107, 113, 132, alpha * 3 / 4);
            const float k = r * 0.8f, t = std::max(1.0f, r * 0.14f);
            dl->AddLine({c.x - k, c.y + k}, {c.x + k, c.y - k}, line, t);
            dl->AddLine({c.x - k, c.y}, {c.x, c.y - k}, line, t);
            dl->AddLine({c.x, c.y + k}, {c.x + k, c.y}, line, t);
        }
        break;
    }
    case def::Shape::None:
        break;
    }
}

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
    auto tile_mid = [&](int i) {
        const ImVec2 a = tile_min(i);
        return ImVec2(a.x + cell * 0.5f, a.y + cell * 0.5f);
    };
    auto is_removed = [&](int i) { return i < (int)marks.removed.size() && marks.removed[i]; };
    const bool highlighting = marks.highlight >= 0;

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
    for (size_t k = 1; k + 1 < marks.path.size(); ++k)   // without its two ends
        dl->AddCircleFilled(tile_mid(marks.path[k]), std::max(1.5f, cell * 0.09f), kPath, 12);

    // While an object is highlighted, everything else steps back.
    if (highlighting) {
        dl->AddRectFilled(origin, ImVec2(origin.x + cell * cols, origin.y + cell * rows), kDim);
    }
    const float pulse = 0.65f + 0.35f * std::sin((float)ImGui::GetTime() * 5.0f);
    for (int y = y0; y <= y1; ++y) {
        for (int x = x0; x <= x1; ++x) {
            const int i = level.cell(x, y);
            const bool lit_ground = highlighting && level.ground[i] == marks.highlight;
            const int t = level.thing[i];
            const bool lit_thing = highlighting && t == marks.highlight && !is_removed(i);
            if (lit_ground) {   // redraw the tile on top of the dimming
                const ImVec2 a = tile_min(i);
                dl->AddRectFilled(a, ImVec2(a.x + cell, a.y + cell),
                                  color_of(game.objects[level.ground[i]].look.color));
            }
            if (t >= 0 && !is_removed(i)) {
                const int alpha = highlighting && !lit_thing ? 110 : 255;
                draw_object_icon(dl, game.objects[t].look, tile_mid(i), cell * 0.32f, alpha);
            }
            if (lit_ground || lit_thing) {
                const ImVec2 a = tile_min(i);
                dl->AddRect(ImVec2(a.x + 1.5f, a.y + 1.5f), ImVec2(a.x + cell - 1.5f, a.y + cell - 1.5f),
                            IM_COL32(241, 235, 221, (int)(255 * pulse)), cell * 0.18f, 0,
                            std::max(1.5f, cell * 0.06f));
            }
        }
    }

    for (int i : marks.bad) {
        const ImVec2 a = tile_min(i);
        dl->AddRect(ImVec2(a.x + 1, a.y + 1), ImVec2(a.x + cell - 1, a.y + cell - 1), kBad,
                    cell * 0.15f, 0, std::max(2.0f, cell * 0.08f));
    }
    if (marks.hero >= 0) {
        const ImVec2 c = tile_mid(marks.hero);
        def::Look look{0xA8F0A0, def::Shape::Circle};
        if (const def::Object* hero = hero_object(game)) look = hero->look;
        dl->AddCircleFilled(c, cell * 0.38f, kHeroRing, 32);
        draw_object_icon(dl, look, c, cell * 0.3f);
    }
    for (const auto& p : marks.popups) {
        if (p.cell < 0 || p.age >= 1.0f) continue;
        ImFont* font = ui::fonts().bold ? ui::fonts().bold : ImGui::GetFont();
        const float size = std::max(ImGui::GetFontSize(), cell * 0.42f);
        const ImVec2 ts = font->CalcTextSizeA(size, FLT_MAX, 0.0f, p.text.c_str());
        const ImVec2 c = tile_mid(p.cell);
        const ImVec2 pos(c.x - ts.x * 0.5f, c.y - cell * 0.55f - cell * 0.6f * p.age - ts.y * 0.5f);
        const int alpha = (int)(255 * (1.0f - p.age * p.age));
        const ImU32 col = (p.color & ~IM_COL32_A_MASK) | ((ImU32)alpha << IM_COL32_A_SHIFT);
        dl->AddText(font, size, ImVec2(pos.x + 1, pos.y + 1), IM_COL32(0, 0, 0, alpha), p.text.c_str());
        dl->AddText(font, size, pos, col, p.text.c_str());
    }

    ImGui::Dummy(ImVec2(width, height));
}
