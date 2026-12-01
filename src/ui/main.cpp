// Alper's Playtester, the designer's level tool.
//
// Part 5 of the tool: the screen. Everything on it is drawn from the game
// definition (part 1) and the results of the other parts, so this file has no
// game-specific code. A new game needs no change here.
//
//   playtester [--seed N] [--tab N] [--level N] [--moves UDLR...] [--snapshot out.bmp]
//
// --tab picks the category tab, --level shows a level file instead of the
// generator, --moves starts the play preview and makes these moves.
// --snapshot renders a few frames, saves the window as a BMP and quits; it is
// for checking the tool without looking at it.

#include "core/checks/generation_loop.hpp"
#include "core/definition/definition.hpp"
#include "core/level/generator_source.hpp"
#include "core/level/level_file.hpp"
#include "core/rules/rules.hpp"
#include "games/games.hpp"
#include "ui/map_view.hpp"
#include "ui/ui_style.hpp"

#include "imgui.h"
#include "imgui_impl_sdl3.h"
#include "imgui_impl_sdlrenderer3.h"
#include <SDL3/SDL.h>
#include <SDL3/SDL_main.h>

#include <algorithm>
#include <cstdio>
#include <filesystem>
#include <random>
#include <string>
#include <system_error>
#include <vector>

#ifndef SCRIPT_DIR
#define SCRIPT_DIR "scripts"
#endif
#ifndef LEVEL_DIR
#define LEVEL_DIR "levels"
#endif
#ifndef ASSET_DIR
#define ASSET_DIR "assets"
#endif

namespace fs = std::filesystem;

namespace {

const char* const kTitle = "Alper's Playtester";

// Short tab labels for the five fixed categories. The full name is the
// heading inside the tab.
const char* const kTabLabels[def::kCategoryCount] = {"Environment", "Character", "Threat",
                                                     "Items", "Goal"};

uint32_t random_seed() {
    static std::mt19937 rng{std::random_device{}()};
    return rng() % 100000;   // short IDs are easier to read and type
}

// ── App state ────────────────────────────────────────────────────────────────

enum class Source { Generator, File };

struct App {
    std::vector<def::GameDefinition> games;      // with the designer's values
    std::vector<def::GameDefinition> defaults;   // as the programmer wrote them
    int      game = 0;
    Source   source = Source::Generator;
    int      file = 0;
    uint32_t seed = 42;
    int      tab = 0;
    bool     show_path = true;

    GeneratorSource  generator;
    GenerationReport report;
    std::string      file_error;

    // The play preview: the designer plays the current level by hand.
    bool                      playing = false;
    rules::State              play;
    std::vector<rules::Event> log;

    fs::file_time_type script_time{};
    double next_file_check = 0.0;

    def::GameDefinition& def() { return games[game]; }

    std::string script_path() { return std::string(SCRIPT_DIR) + "/" + def().generator.script; }

    void load_script() {
        generator.load(script_path());
        std::error_code ec;
        script_time = fs::last_write_time(script_path(), ec);
    }

    void select_game(int g) {
        game = g;
        if (def().level_files.empty()) source = Source::Generator;
        file = 0;
        load_script();
        generate();
    }

    void start_play() {
        play = rules::start(def(), report.level, report.seed);
        log.clear();
        playing = true;
    }

    void move(rules::Dir d) {
        for (auto& e : rules::step(def(), report.level, play, d)) log.push_back(e);
        if (log.size() > 50) log.erase(log.begin(), log.end() - 50);
    }

    void generate() {
        playing = false;
        file_error.clear();
        if (source == Source::Generator) {
            report = generate_until_pass(def(), generator, seed);
            return;
        }
        const std::string path =
            std::string(LEVEL_DIR) + "/" + def().level_dir + "/" + def().level_files[file];
        const LevelLoad load = load_level_file(def(), path);
        file_error = load.error;
        report = check_level(def(), load.level);
    }

    // Reloads the script when its file changes, so edits show up without a
    // reload button. Checked twice a second.
    void watch_script() {
        const double now = ImGui::GetTime();
        if (now < next_file_check) return;
        next_file_check = now + 0.5;
        std::error_code ec;
        const auto t = fs::last_write_time(script_path(), ec);
        if (!ec && t != script_time) {
            load_script();
            generate();
        }
    }
};

// ── Small helpers ────────────────────────────────────────────────────────────

void gap(float lines) { ImGui::Dummy(ImVec2(0, ImGui::GetFontSize() * lines)); }

void heading(const char* text, float size = 1.15f) {
    ImGui::PushFont(ui::fonts().bold, ImGui::GetStyle().FontSizeBase * size);
    ImGui::TextUnformatted(text);
    ImGui::PopFont();
}

void muted_wrapped(const std::string& text) {
    if (text.empty()) return;
    ImGui::PushStyleColor(ImGuiCol_Text, ui::color::muted);
    ImGui::PushTextWrapPos(0.0f);
    ImGui::TextUnformatted(text.c_str());
    ImGui::PopTextWrapPos();
    ImGui::PopStyleColor();
}

// A label on the left and a value on the right of the same line.
void label_with_value(const char* label, const std::string& value, const std::string& help,
                      bool faded) {
    gap(0.25f);
    ImGui::PushStyleColor(ImGuiCol_Text, faded ? ui::color::muted : ui::color::text);
    ImGui::TextUnformatted(label);
    ImGui::PopStyleColor();
    if (!help.empty()) ImGui::SetItemTooltip("%s", help.c_str());
    ImGui::SameLine(ImGui::GetCursorPosX() + ImGui::GetContentRegionAvail().x -
                    ImGui::CalcTextSize(value.c_str()).x);
    ImGui::PushFont(ui::fonts().bold, 0.0f);
    ImGui::PushStyleColor(ImGuiCol_Text, faded ? ui::color::muted : ui::color::text);
    ImGui::TextUnformatted(value.c_str());
    ImGui::PopStyleColor();
    ImGui::PopFont();
}

std::string value_text(const def::Param& p) {
    switch (p.type) {
    case def::ParamType::Number: return std::to_string(p.value);
    case def::ParamType::Amount:
        return p.random ? std::to_string(p.lo) + " to " + std::to_string(p.hi) + " (random)"
                        : std::to_string(p.value);
    case def::ParamType::Choice:
        return p.value >= 0 && p.value < (int)p.options.size() ? p.options[p.value] : "";
    case def::ParamType::Toggle: return p.value ? "On" : "Off";
    }
    return "";
}

// A small picture of an object's Look, at the start of a line.
void swatch(const def::Object& o) {
    const float size = ImGui::GetTextLineHeight();
    const ImVec2 p = ImGui::GetCursorScreenPos();
    const ImVec2 c(p.x + size * 0.5f, p.y + size * 0.5f);
    const ImU32 col = IM_COL32((o.look.color >> 16) & 0xFF, (o.look.color >> 8) & 0xFF,
                               o.look.color & 0xFF, 255);
    ImDrawList* dl = ImGui::GetWindowDrawList();
    const float r = size * 0.36f;
    switch (o.look.shape) {
    case def::Shape::Circle:   dl->AddCircleFilled(c, r, col, 24); break;
    case def::Shape::Diamond:  dl->AddQuadFilled({c.x, c.y - r}, {c.x + r, c.y}, {c.x, c.y + r}, {c.x - r, c.y}, col); break;
    case def::Shape::Triangle: dl->AddTriangleFilled({c.x, c.y - r}, {c.x + r, c.y + r * 0.8f}, {c.x - r, c.y + r * 0.8f}, col); break;
    case def::Shape::Square:   dl->AddRectFilled({c.x - r * 0.8f, c.y - r * 0.8f}, {c.x + r * 0.8f, c.y + r * 0.8f}, col, r * 0.25f); break;
    case def::Shape::Fill: {   // a small block of tiles, so it does not look like a check box
        const float q = r * 0.95f;
        for (int k = 0; k < 4; ++k) {
            const float ox = (k % 2 == 0 ? -q : 0.08f * q), oy = (k < 2 ? -q : 0.08f * q);
            dl->AddRectFilled({c.x + ox, c.y + oy}, {c.x + ox + q * 0.92f, c.y + oy + q * 0.92f}, col, 1.5f);
        }
        const unsigned lum = ((o.look.color >> 16) & 0xFF) + ((o.look.color >> 8) & 0xFF) + (o.look.color & 0xFF);
        if (lum < 120)   // very dark tiles get a faint outline so they show on the panel
            dl->AddRect({c.x - q, c.y - q}, {c.x + q, c.y + q}, IM_COL32(107, 113, 132, 160), 1.5f);
        break;
    }
    case def::Shape::None: break;
    }
    ImGui::Dummy(ImVec2(size, size));
    ImGui::SameLine(0, size * 0.45f);
}

// ── Parameters ───────────────────────────────────────────────────────────────

// Draws one parameter with the control that fits its type. A parameter the
// designer cannot change shows only its value. Returns true on a change.
bool draw_param(def::Param& p) {
    if (!p.visible) return false;
    ImGui::PushID(p.id.c_str());
    bool changed = false;

    if (!p.editable) {
        label_with_value(p.label.c_str(), value_text(p), p.help, true);
        ImGui::PopID();
        return false;
    }

    switch (p.type) {
    case def::ParamType::Number:
        label_with_value(p.label.c_str(), value_text(p), p.help, false);
        changed |= ui::slider("##value", &p.value, p.min, p.max);
        break;

    case def::ParamType::Amount: {
        label_with_value(p.label.c_str(), value_text(p), p.help, false);
        const char* modes[] = {"Fixed", "Random"};
        int mode = p.random ? 1 : 0;
        if (ui::segmented("##mode", modes, 2, &mode)) {
            if (mode == 1 && !p.random) {   // start the range around the fixed value
                p.lo = std::max(p.min, p.value - 3);
                p.hi = std::min(p.max, p.value + 3);
            }
            if (mode == 0 && p.random) p.value = (p.lo + p.hi) / 2;
            p.random = mode == 1;
            changed = true;
        }
        if (!p.random) {
            changed |= ui::slider("##value", &p.value, p.min, p.max);
        } else {
            label_with_value("From", std::to_string(p.lo), "", true);
            if (ui::slider("##lo", &p.lo, p.min, p.max)) {
                p.hi = std::max(p.hi, p.lo);
                changed = true;
            }
            label_with_value("To", std::to_string(p.hi), "", true);
            if (ui::slider("##hi", &p.hi, p.min, p.max)) {
                p.lo = std::min(p.lo, p.hi);
                changed = true;
            }
        }
        break;
    }

    case def::ParamType::Choice: {
        label_with_value(p.label.c_str(), "", p.help, false);
        std::vector<const char*> labels;
        for (const auto& o : p.options) labels.push_back(o.c_str());
        if (labels.size() <= 4) {
            changed |= ui::segmented("##choice", labels.data(), (int)labels.size(), &p.value);
        } else {
            ImGui::SetNextItemWidth(-1);
            changed |= ImGui::Combo("##choice", &p.value, labels.data(), (int)labels.size());
        }
        break;
    }

    case def::ParamType::Toggle: {
        gap(0.25f);
        bool on = p.value != 0;
        if (ImGui::Checkbox(p.label.c_str(), &on)) {
            p.value = on ? 1 : 0;
            changed = true;
        }
        if (!p.help.empty()) ImGui::SetItemTooltip("%s", p.help.c_str());
        break;
    }
    }
    ImGui::PopID();
    return changed;
}

bool any_visible(const std::vector<def::Param>& params) {
    for (const auto& p : params)
        if (p.visible) return true;
    return false;
}

bool draw_object(def::Object& o) {
    bool changed = false;
    ImGui::PushID(o.id.c_str());
    gap(0.5f);
    if (o.layer != def::Layer::None || o.category == def::Category::MainCharacter) swatch(o);
    ImGui::PushFont(ui::fonts().bold, 0.0f);
    ImGui::TextUnformatted(o.name.c_str());
    ImGui::PopFont();
    muted_wrapped(o.description);
    for (auto& p : o.properties) changed |= draw_param(p);
    if (any_visible(o.placement)) {
        gap(0.3f);
        ImGui::TextColored(ui::color::faint, "PLACEMENT");
        ImGui::SetItemTooltip("How the generator places this object.");
        for (auto& p : o.placement) changed |= draw_param(p);
    }
    gap(0.3f);
    ImGui::Separator();
    ImGui::PopID();
    return changed;
}

bool draw_goal(def::GameDefinition& game) {
    bool changed = false;
    gap(0.4f);
    ImGui::PushFont(ui::fonts().bold, 0.0f);
    ImGui::TextUnformatted("Win");
    ImGui::PopFont();
    for (const auto& c : game.goal.win) muted_wrapped(c.label);
    gap(0.2f);
    ImGui::PushFont(ui::fonts().bold, 0.0f);
    ImGui::TextUnformatted("Lose");
    ImGui::PopFont();
    for (const auto& c : game.goal.lose) muted_wrapped(c.label);
    gap(0.3f);
    ImGui::Separator();

    gap(0.3f);
    heading("Checks", 1.0f);
    muted_wrapped("Every generated level is checked. A level that fails is made again with "
                  "the next ID, up to the number of tries.");
    for (auto& check : game.goal.checks) {
        ImGui::PushID(check.id.c_str());
        gap(0.5f);
        if (check.needs_agents) ImGui::BeginDisabled();
        ImGui::PushFont(ui::fonts().bold, 0.0f);
        ImGui::TextUnformatted(check.label.c_str());
        ImGui::PopFont();

        def::Param* enabled = nullptr;
        for (auto& p : check.settings)
            if (p.id == "enabled") enabled = &p;
        if (enabled && enabled->editable) {
            ImGui::SameLine(ImGui::GetCursorPosX() + ImGui::GetContentRegionAvail().x -
                            ImGui::GetFrameHeight() - ImGui::CalcTextSize("On").x -
                            ImGui::GetStyle().ItemInnerSpacing.x);
            bool on = enabled->value != 0;
            if (ImGui::Checkbox("On", &on)) {
                enabled->value = on ? 1 : 0;
                changed = true;
            }
        }
        if (check.needs_agents) {
            ImGui::SameLine();
            ImGui::TextDisabled("(comes with agents)");
        }
        muted_wrapped(check.help);
        if (!enabled || enabled->value)
            for (auto& p : check.settings)
                if (p.id != "enabled") changed |= draw_param(p);
        if (check.needs_agents) ImGui::EndDisabled();
        ImGui::PopID();
    }
    return changed;
}

// ── Left panel ───────────────────────────────────────────────────────────────

bool draw_generation(App& app) {
    bool changed = false;
    def::GameDefinition& game = app.def();

    // Game
    ImGui::AlignTextToFramePadding();
    ImGui::TextUnformatted("Game");
    ImGui::SameLine(ImGui::GetFontSize() * 5.0f);
    ImGui::SetNextItemWidth(-ImGui::GetFontSize() * 1.6f);
    if (ImGui::BeginCombo("##game", game.name.c_str())) {
        for (int i = 0; i < (int)app.games.size(); ++i)
            if (ImGui::Selectable(app.games[i].name.c_str(), i == app.game) && i != app.game) {
                app.select_game(i);
                changed = false;   // select_game already generated
            }
        ImGui::EndCombo();
    }
    ui::help_icon(app.def().description.c_str());

    // Where the level comes from
    if (!app.def().level_files.empty()) {
        gap(0.2f);
        const char* sources[] = {"Generator", "Level files"};
        int s = app.source == Source::Generator ? 0 : 1;
        if (ui::segmented("##source", sources, 2, &s)) {
            app.source = s == 0 ? Source::Generator : Source::File;
            changed = true;
        }
    }

    gap(0.4f);
    const float w = ImGui::GetContentRegionAvail().x;
    if (app.source == Source::Generator) {
        if (ui::primary_button("Generate new level", ImVec2(w, ImGui::GetFrameHeight() * 1.5f))) {
            app.seed = random_seed();
            changed = true;
        }
        ImGui::AlignTextToFramePadding();
        ImGui::TextDisabled("ID");
        ImGui::SameLine();
        ImGui::SetNextItemWidth(ImGui::GetFontSize() * 6.0f);
        changed |= ImGui::InputScalar("##id", ImGuiDataType_U32, &app.seed);
        ui::help_icon("Every level has an ID. Type an ID to get the same level back. "
                      "Press G for a new level.");
        changed |= draw_param(app.def().generator.try_limit);
    } else {
        std::vector<const char*> names;
        for (const auto& f : app.def().level_files) names.push_back(f.c_str());
        ImGui::SetNextItemWidth(-1);
        changed |= ImGui::Combo("##file", &app.file, names.data(), (int)names.size());
        muted_wrapped("A ready-made level. Placement values do not change it, but the checks "
                      "still run.");
    }
    return changed;
}

void draw_problems(App& app) {
    std::string text;
    if (!app.generator.error().empty()) text += "Script error: " + app.generator.error() + "\n";
    for (const auto& name : app.generator.unknown_params(app.def()))
        text += "The script has no param '" + name + "'.\n";
    if (!app.file_error.empty()) text += app.file_error + "\n";
    const std::string warnings = app.generator.warnings();
    if (text.empty() && warnings.empty()) return;
    gap(0.5f);
    ImGui::PushTextWrapPos(0.0f);
    if (!text.empty()) ImGui::TextColored(ui::color::bad, "%s", text.c_str());
    if (!warnings.empty()) ImGui::TextColored(ui::color::warn, "%s", warnings.c_str());
    ImGui::PopTextWrapPos();
}

void draw_settings(App& app, int forced_tab) {
    bool changed = false;

    ImGui::PushFont(ui::fonts().bold, ImGui::GetStyle().FontSizeBase * 1.45f);
    ImGui::TextUnformatted(kTitle);
    ImGui::PopFont();
    gap(0.5f);

    changed |= draw_generation(app);
    gap(0.5f);

    def::GameDefinition& game = app.def();
    if (ImGui::BeginTabBar("categories", ImGuiTabBarFlags_FittingPolicyShrink)) {
        for (int c = 0; c < def::kCategoryCount; ++c) {
            const ImGuiTabItemFlags flags = c == forced_tab ? ImGuiTabItemFlags_SetSelected : 0;
            if (!ImGui::BeginTabItem(kTabLabels[c], nullptr, flags)) continue;
            app.tab = c;
            ImGui::BeginChild("tab", ImVec2(0, -ImGui::GetFrameHeightWithSpacing() * 1.3f));
            gap(0.3f);
            heading(def::category_name((def::Category)c));
            if ((def::Category)c == def::Category::Goal) {
                changed |= draw_goal(game);
            } else {
                bool any = false;
                for (auto& o : game.objects)
                    if ((int)o.category == c) {
                        changed |= draw_object(o);
                        any = true;
                    }
                if (!any) muted_wrapped("This game has nothing in this category.");
            }
            draw_problems(app);
            ImGui::EndChild();
            ImGui::EndTabItem();
        }
        ImGui::EndTabBar();
    }

    ImGui::SetCursorPosX(ImGui::GetCursorPosX() - ImGui::GetStyle().FramePadding.x);
    if (ui::subtle_button("Reset settings")) {
        game = app.defaults[app.game];
        changed = true;
    }

    if (changed) app.generate();
}

// ── Map pane ─────────────────────────────────────────────────────────────────

def::CheckKind kind_of(const def::GameDefinition& game, const std::string& id) {
    for (const auto& c : game.goal.checks)
        if (c.id == id) return c.kind;
    return def::CheckKind::Connectivity;
}

// The right end of the status row: buttons and the path toggle.
void draw_status_controls(App& app) {
    const ImGuiStyle& st = ImGui::GetStyle();
    const char* play_label = app.playing ? "Stop" : "Play";
    const float play_w = ImGui::CalcTextSize("Restart").x + st.FramePadding.x * 2;
    const float path_w = ImGui::CalcTextSize("Show path").x + ImGui::GetFrameHeight() + st.ItemInnerSpacing.x;
    const float restart_w = app.playing ? play_w + st.ItemSpacing.x : 0.0f;
    ImGui::SameLine(ImGui::GetCursorPosX() + ImGui::GetContentRegionAvail().x - path_w - play_w -
                    restart_w - st.ItemSpacing.x * 2);
    if (app.playing) {
        if (ImGui::Button("Restart", ImVec2(play_w, 0))) app.start_play();
        ImGui::SameLine();
    }
    const bool can_play = !app.report.level.empty();
    if (!can_play) ImGui::BeginDisabled();
    if (app.playing ? ImGui::Button(play_label, ImVec2(play_w, 0))
                    : ui::primary_button(play_label, ImVec2(play_w, 0))) {
        if (app.playing) app.playing = false;
        else app.start_play();
    }
    if (!can_play) ImGui::EndDisabled();
    ImGui::SetItemTooltip("Play this level yourself with the arrow keys.");
    ImGui::SameLine(0, st.ItemSpacing.x * 2);
    ImGui::Checkbox("Show path", &app.show_path);
    ImGui::SetItemTooltip("Dots show the shortest path from the start to the goal.");
}

void draw_status(App& app) {
    const GenerationReport& r = app.report;
    if (app.playing) {
        const rules::State& s = app.play;
        const char* text = s.result == rules::Result::Won    ? "Won"
                         : s.result == rules::Result::Lost   ? "Lost"
                                                             : "Playing";
        ImGui::AlignTextToFramePadding();
        if (s.result == rules::Result::Playing) {
            ImGui::PushFont(ui::fonts().bold, 0.0f);
            ImGui::TextColored(ui::color::good, "%s", text);
            ImGui::PopFont();
        } else {
            ui::status(s.result == rules::Result::Won, text);
        }
        std::string line;
        for (int i = 0; i < (int)s.stats.size(); ++i) {
            line += app.def().stats[i].label + " " + std::to_string(s.stats[i]);
            line += "   ";
        }
        line += "Turn " + std::to_string(s.turn);
        ImGui::SameLine(0, ImGui::GetFontSize());
        ImGui::AlignTextToFramePadding();
        ImGui::TextUnformatted(line.c_str());
        draw_status_controls(app);
        return;
    }

    char detail[160] = "";
    if (app.source == Source::Generator) {
        if (r.passed)
            std::snprintf(detail, sizeof(detail), "found on try %d of %d, ID %llu", r.tries,
                          r.try_limit, (unsigned long long)r.seed);
        else
            std::snprintf(detail, sizeof(detail), "showing ID %llu", (unsigned long long)r.seed);
        ui::status(r.passed, r.passed ? "Passes all checks"
                                      : ("No level passed in " + std::to_string(r.try_limit) +
                                         " tries").c_str());
    } else {
        std::snprintf(detail, sizeof(detail), "%s", app.def().level_files[app.file].c_str());
        ui::status(r.passed, r.passed ? "Passes all checks" : "Fails some checks");
    }
    ImGui::SameLine();
    ImGui::TextDisabled("%s", detail);
    draw_status_controls(app);
}

void draw_log(App& app) {
    heading("Play", 1.0f);
    if (app.log.empty()) {
        ImGui::TextDisabled("Move the hero with the arrow keys or W, A, S, D.");
        return;
    }
    const int shown = 6;
    const int first = std::max(0, (int)app.log.size() - shown);
    for (int i = first; i < (int)app.log.size(); ++i) {
        const bool newest = i == (int)app.log.size() - 1;
        if (newest) ImGui::TextUnformatted(app.log[i].text.c_str());
        else ImGui::TextDisabled("%s", app.log[i].text.c_str());
    }
}

void draw_results(App& app) {
    const GenerationReport& r = app.report;
    heading("Checks", 1.0f);
    for (const auto& res : r.results) {
        if (!res.ran) {
            ImGui::TextDisabled("%s: %s", res.label.c_str(), res.reason.c_str());
            continue;
        }
        ui::status(res.passed, res.label.c_str());
        ImGui::SameLine();
        ImGui::TextDisabled("%s", res.reason.c_str());
    }
    if (!r.passed && !r.failures.empty() && app.source == Source::Generator) {
        gap(0.3f);
        ImGui::PushTextWrapPos(0.0f);
        for (const auto& f : r.failures)
            ImGui::TextColored(ui::color::warn, "%s failed in %d of %d tries. %s", f.label.c_str(),
                               f.count, r.tries, f.hint.c_str());
        ImGui::PopTextWrapPos();
    }
}

void draw_canvas(App& app) {
    draw_status(app);

    MapMarks marks;
    if (app.playing) {
        marks.hero = app.play.hero;
        marks.removed = app.play.removed;
    }
    for (const auto& res : app.report.results) {
        if (!res.ran) continue;
        const def::CheckKind kind = kind_of(app.def(), res.id);
        if (kind == def::CheckKind::Connectivity && !res.passed)
            marks.bad.insert(marks.bad.end(), res.cells.begin(), res.cells.end());
        if (kind == def::CheckKind::Distance && app.show_path) marks.path = res.cells;
    }

    const float line = ImGui::GetTextLineHeightWithSpacing();
    const float results_h = app.playing
        ? line * 7.5f
        : line * ((float)app.report.results.size() + 1.5f) +
              (app.report.passed ? 0.0f : line * (float)app.report.failures.size());
    const float legend_h = ImGui::GetTextLineHeight() + ImGui::GetStyle().ItemSpacing.y * 2;
    draw_level(app.def(), app.report.level,
               std::max(50.0f, ImGui::GetContentRegionAvail().y - legend_h - results_h), marks);
    draw_legend(app.def());
    gap(0.4f);
    if (app.playing) draw_log(app);
    else draw_results(app);
}

void handle_play_keys(App& app) {
    if (!app.playing || ImGui::GetIO().WantTextInput) return;
    struct Key { ImGuiKey a, b; rules::Dir d; };
    const Key keys[] = {
        {ImGuiKey_UpArrow, ImGuiKey_W, rules::Dir::Up},
        {ImGuiKey_DownArrow, ImGuiKey_S, rules::Dir::Down},
        {ImGuiKey_LeftArrow, ImGuiKey_A, rules::Dir::Left},
        {ImGuiKey_RightArrow, ImGuiKey_D, rules::Dir::Right},
    };
    for (const auto& k : keys)
        if (ImGui::IsKeyPressed(k.a) || ImGui::IsKeyPressed(k.b)) app.move(k.d);
}

void draw_ui(App& app, float scale, int forced_tab) {
    app.watch_script();
    handle_play_keys(app);
    if (!ImGui::GetIO().WantTextInput && app.source == Source::Generator &&
        ImGui::IsKeyPressed(ImGuiKey_G, false)) {
        app.seed = random_seed();
        app.generate();
    }

    const ImGuiViewport* vp = ImGui::GetMainViewport();
    ImGui::SetNextWindowPos(vp->WorkPos);
    ImGui::SetNextWindowSize(vp->WorkSize);
    ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(12 * scale, 12 * scale));
    ImGui::Begin(kTitle, nullptr,
                 ImGuiWindowFlags_NoDecoration | ImGuiWindowFlags_NoMove |
                 ImGuiWindowFlags_NoSavedSettings | ImGuiWindowFlags_NoBringToFrontOnFocus);
    ImGui::PopStyleVar();

    ImGui::BeginChild("settings", ImVec2(430.0f * scale, 0), ImGuiChildFlags_AlwaysUseWindowPadding);
    draw_settings(app, forced_tab);
    ImGui::EndChild();

    ImGui::SameLine(0, 12 * scale);
    ImGui::PushStyleColor(ImGuiCol_ChildBg, ui::color::canvas);
    ImGui::BeginChild("canvas", ImVec2(0, 0), ImGuiChildFlags_AlwaysUseWindowPadding,
                      ImGuiWindowFlags_NoScrollbar | ImGuiWindowFlags_NoScrollWithMouse);
    draw_canvas(app);
    ImGui::EndChild();
    ImGui::PopStyleColor();

    ImGui::End();
}

}  // namespace

int main(int argc, char** argv) {
    std::string snapshot;
    uint32_t seed = 42;
    int tab = -1, level_file = -1;
    std::string moves;
    for (int i = 1; i < argc; ++i) {
        const std::string arg = argv[i];
        if (arg == "--seed" && i + 1 < argc) seed = (uint32_t)std::stoul(argv[++i]);
        else if (arg == "--snapshot" && i + 1 < argc) snapshot = argv[++i];
        else if (arg == "--tab" && i + 1 < argc) tab = std::stoi(argv[++i]);
        else if (arg == "--level" && i + 1 < argc) level_file = std::stoi(argv[++i]);
        else if (arg == "--moves" && i + 1 < argc) moves = argv[++i];
    }

    App app;
    app.games = all_games();
    app.defaults = app.games;
    app.seed = seed;
    for (const auto& game : app.games)
        for (const auto& problem : def::validate(game))
            std::fprintf(stderr, "Definition problem: %s\n", problem.c_str());
    if (level_file >= 0 && level_file < (int)app.games[0].level_files.size()) {
        app.source = Source::File;
        app.file = level_file;
    }
    app.select_game(0);
    if (app.source == Source::File && level_file >= 0) {
        app.source = Source::File;
        app.file = level_file;
        app.generate();
    }
    if (!app.generator.error().empty()) std::fprintf(stderr, "%s\n", app.generator.error().c_str());
    if (!moves.empty()) {
        app.start_play();
        for (char c : moves) {
            if (c == 'U') app.move(rules::Dir::Up);
            if (c == 'D') app.move(rules::Dir::Down);
            if (c == 'L') app.move(rules::Dir::Left);
            if (c == 'R') app.move(rules::Dir::Right);
        }
    }

    if (!SDL_Init(SDL_INIT_VIDEO)) {
        std::fprintf(stderr, "SDL_Init failed: %s\n", SDL_GetError());
        return 1;
    }
    const float scale = SDL_GetDisplayContentScale(SDL_GetPrimaryDisplay());
    SDL_Window* window = SDL_CreateWindow(kTitle, (int)(1280 * scale), (int)(860 * scale),
        SDL_WINDOW_RESIZABLE | SDL_WINDOW_HIDDEN | SDL_WINDOW_HIGH_PIXEL_DENSITY);
    if (!window) {
        std::fprintf(stderr, "SDL_CreateWindow failed: %s\n", SDL_GetError());
        return 1;
    }
    SDL_Renderer* renderer = SDL_CreateRenderer(window, nullptr);
    if (!renderer) {
        std::fprintf(stderr, "SDL_CreateRenderer failed: %s\n", SDL_GetError());
        return 1;
    }
    SDL_SetRenderVSync(renderer, 1);
    SDL_SetWindowMinimumSize(window, (int)(960 * scale), (int)(640 * scale));
    SDL_SetWindowPosition(window, SDL_WINDOWPOS_CENTERED, SDL_WINDOWPOS_CENTERED);
    SDL_ShowWindow(window);

    IMGUI_CHECKVERSION();
    ImGui::CreateContext();
    ImGuiIO& io = ImGui::GetIO();
    io.IniFilename = nullptr;   // no imgui.ini next to the tool
    ui::setup(ASSET_DIR, scale);
    ImGui_ImplSDL3_InitForSDLRenderer(window, renderer);
    ImGui_ImplSDLRenderer3_Init(renderer);

    bool done = false;
    int frame = 0;
    while (!done) {
        SDL_Event event;
        while (SDL_PollEvent(&event)) {
            ImGui_ImplSDL3_ProcessEvent(&event);
            if (event.type == SDL_EVENT_QUIT) done = true;
            if (event.type == SDL_EVENT_WINDOW_CLOSE_REQUESTED &&
                event.window.windowID == SDL_GetWindowID(window))
                done = true;
            // Esc closes the tool, but not while a text box (like the ID box) is being edited.
            if (event.type == SDL_EVENT_KEY_DOWN && event.key.key == SDLK_ESCAPE &&
                !io.WantTextInput)
                done = true;
        }
        if (SDL_GetWindowFlags(window) & SDL_WINDOW_MINIMIZED) {
            SDL_Delay(10);
            continue;
        }

        ImGui_ImplSDLRenderer3_NewFrame();
        ImGui_ImplSDL3_NewFrame();
        ImGui::NewFrame();
        draw_ui(app, scale, frame < 2 ? tab : -1);
        ImGui::Render();

        SDL_SetRenderScale(renderer, io.DisplayFramebufferScale.x, io.DisplayFramebufferScale.y);
        SDL_SetRenderDrawColor(renderer, 18, 22, 31, 255);
        SDL_RenderClear(renderer);
        ImGui_ImplSDLRenderer3_RenderDrawData(ImGui::GetDrawData(), renderer);

        if (!snapshot.empty() && ++frame == 4) {
            if (SDL_Surface* shot = SDL_RenderReadPixels(renderer, nullptr)) {
                if (!SDL_SaveBMP(shot, snapshot.c_str()))
                    std::fprintf(stderr, "SDL_SaveBMP failed: %s\n", SDL_GetError());
                SDL_DestroySurface(shot);
            }
            done = true;
        } else if (snapshot.empty()) {
            ++frame;
        }
        SDL_RenderPresent(renderer);
    }

    ImGui_ImplSDLRenderer3_Shutdown();
    ImGui_ImplSDL3_Shutdown();
    ImGui::DestroyContext();
    SDL_DestroyRenderer(renderer);
    SDL_DestroyWindow(window);
    SDL_Quit();
    return 0;
}
