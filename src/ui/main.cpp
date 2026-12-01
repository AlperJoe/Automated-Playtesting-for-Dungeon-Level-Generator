// Alper's Playtester, the designer's level tool.
//
// Part 5 of the tool: the screen. Everything on it is drawn from the game
// definition (part 1) and the results of the other parts, so this file has no
// game-specific code. A new game needs no change here.
//
// Layout: a strip of categories on the left, the objects of the chosen
// category in the middle, and the level on the right with its actions above
// it. The panel and the map are linked: pointing at an object lights up its
// tiles on the map.
//
//   playtester [--seed N] [--tab N] [--level N] [--open ID] [--hover ID]
//              [--moves UDLR...] [--snapshot out.bmp]
//
// --tab picks the category, --level shows a level file instead of the
// generator, --open opens an object's details, --hover lights up an object,
// --moves starts the play preview and makes these moves. --snapshot renders a
// few frames, saves the window as a BMP and quits; it is for checking the
// tool without looking at it.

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
#include <set>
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

uint32_t random_seed() {
    static std::mt19937 rng{std::random_device{}()};
    return rng() % 100000;   // short IDs are easier to read and type
}

ImU32 u32(const ImVec4& c, float alpha = 1.0f) {
    return ImGui::GetColorU32(ImVec4(c.x, c.y, c.z, c.w * alpha));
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
    int      category = 2;                       // Threat: the most telling first view
    std::set<std::string> open;                  // objects whose details are open

    GeneratorSource  generator;
    GenerationReport report;
    std::string      file_error;

    // What the pointer is on this frame, so the map can answer.
    int         hover_object = -1;
    std::string hover_check;
    int         forced_hover = -1;

    // The play preview: the designer plays the current level by hand.
    bool                      playing = false;
    rules::State              play;
    std::vector<rules::Event> log;
    std::vector<MapPopup>     popups;
    std::vector<double>       popup_start;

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

    void start_play() {
        play = rules::start(def(), report.level, report.seed);
        log.clear();
        popups.clear();
        popup_start.clear();
        playing = true;
    }

    void move(rules::Dir d) {
        for (auto& e : rules::step(def(), report.level, play, d)) {
            if (e.stat >= 0 && e.change != 0) {
                MapPopup p;
                p.cell = e.cell;
                p.text = (e.change > 0 ? "+" : "") + std::to_string(e.change) + " " +
                         def().stats[e.stat].label;
                p.color = e.change < 0 ? u32(ui::color::bad) : u32(ui::color::good);
                popups.push_back(p);
                popup_start.push_back(ImGui::GetCurrentContext() ? ImGui::GetTime() : 0.0);
            }
            log.push_back(e);
        }
        if (log.size() > 50) log.erase(log.begin(), log.end() - 50);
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

// ── Small widgets ────────────────────────────────────────────────────────────

void gap(float lines) { ImGui::Dummy(ImVec2(0, ImGui::GetFontSize() * lines)); }

void text_bold(const char* text, float size = 0.0f) {
    ImGui::PushFont(ui::fonts().bold, size > 0 ? ImGui::GetStyle().FontSizeBase * size : 0.0f);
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

void tooltip(const std::string& text) {
    if (text.empty() || !ImGui::IsItemHovered(ImGuiHoveredFlags_ForTooltip)) return;
    if (ImGui::BeginTooltip()) {
        ImGui::PushTextWrapPos(ImGui::GetFontSize() * 22.0f);
        ImGui::TextUnformatted(text.c_str());
        ImGui::PopTextWrapPos();
        ImGui::EndTooltip();
    }
}

// Two or three options side by side, inside a given width.
bool pick(const char* id, const std::vector<std::string>& labels, int* selected, float width) {
    ImGui::PushID(id);
    bool changed = false;
    const float spacing = 2.0f * ImGui::GetStyle().FontScaleDpi;
    const float w = (width - spacing * (labels.size() - 1)) / (float)labels.size();
    for (int i = 0; i < (int)labels.size(); ++i) {
        if (i > 0) ImGui::SameLine(0, spacing);
        const bool on = i == *selected;
        ImGui::PushStyleColor(ImGuiCol_Button, on ? ui::color::frame_on : ui::color::frame);
        ImGui::PushStyleColor(ImGuiCol_Text, on ? ui::color::text : ui::color::muted);
        ImGui::PushID(i);
        if (ImGui::Button(labels[i].c_str(), ImVec2(w, 0)) && !on) {
            *selected = i;
            changed = true;
        }
        ImGui::PopID();
        ImGui::PopStyleColor(2);
    }
    ImGui::PopID();
    return changed;
}

// A number box with − and + buttons, kept inside the parameter's limits.
bool number_box(const char* id, int* value, int min, int max, float width) {
    ImGui::SetNextItemWidth(width);
    int v = *value;
    if (!ImGui::InputInt(id, &v, 1, 5)) return false;
    v = std::clamp(v, min, max);
    if (v == *value) return false;
    *value = v;
    return true;
}

// A small rounded label with a coloured dot, used for check results.
void chip(const std::string& text, const ImVec4& color, bool filled_dot) {
    const ImGuiStyle& st = ImGui::GetStyle();
    const float h = ImGui::GetFrameHeight();
    const float dot = h * 0.18f;
    const ImVec2 ts = ImGui::CalcTextSize(text.c_str());
    const float pad = st.FramePadding.x;
    const ImVec2 p = ImGui::GetCursorScreenPos();
    const ImVec2 size(pad + dot * 2 + pad * 0.7f + ts.x + pad, h);
    ImDrawList* dl = ImGui::GetWindowDrawList();
    dl->AddRectFilled(p, ImVec2(p.x + size.x, p.y + size.y), u32(color, 0.14f), h * 0.5f);
    const ImVec2 c(p.x + pad + dot, p.y + h * 0.5f);
    if (filled_dot) dl->AddCircleFilled(c, dot, u32(color), 16);
    else dl->AddCircle(c, dot, u32(color), 16, 1.5f);
    dl->AddText(ImVec2(c.x + dot + pad * 0.7f, p.y + (h - ts.y) * 0.5f), u32(color), text.c_str());
    ImGui::Dummy(size);
}

std::string value_text(const def::Param& p) {
    switch (p.type) {
    case def::ParamType::Number: return std::to_string(p.value);
    case def::ParamType::Amount:
        return p.random ? std::to_string(p.lo) + " to " + std::to_string(p.hi) : std::to_string(p.value);
    case def::ParamType::Choice:
        return p.value >= 0 && p.value < (int)p.options.size() ? p.options[p.value] : "";
    case def::ParamType::Toggle: return p.value ? "On" : "Off";
    }
    return "";
}

// ── Parameters ───────────────────────────────────────────────────────────────

// One parameter as a line: its name on the left, its control on the right.
// A parameter the designer cannot change shows only its value.
bool param_line(def::Param& p, float right_pad = 0.0f) {
    if (!p.visible) return false;
    ImGui::PushID(p.id.c_str());
    bool changed = false;
    const float avail = ImGui::GetContentRegionAvail().x - right_pad;
    const float ctrl = std::min(avail * 0.58f, ImGui::GetFontSize() * 9.5f);
    const float x_ctrl = ImGui::GetCursorPosX() + avail - ctrl;

    ImGui::AlignTextToFramePadding();
    ImGui::PushStyleColor(ImGuiCol_Text, ui::color::muted);
    ImGui::TextUnformatted(p.label.c_str());
    ImGui::PopStyleColor();
    tooltip(p.help);
    ImGui::SameLine(x_ctrl);

    if (!p.editable) {
        const std::string v = value_text(p);
        ImGui::SetCursorPosX(x_ctrl + ctrl - ImGui::CalcTextSize(v.c_str()).x);
        ImGui::TextDisabled("%s", v.c_str());
        tooltip(p.help);
        ImGui::PopID();
        return false;
    }

    switch (p.type) {
    case def::ParamType::Number:
        changed |= number_box("##v", &p.value, p.min, p.max, ctrl);
        break;
    case def::ParamType::Amount: {
        int mode = p.random ? 1 : 0;
        if (pick("mode", {"Fixed", "Random"}, &mode, ctrl)) {
            if (mode == 1) {   // start the range around the fixed value
                p.lo = std::max(p.min, p.value - 3);
                p.hi = std::min(p.max, p.value + 3);
            } else {
                p.value = (p.lo + p.hi) / 2;
            }
            p.random = mode == 1;
            changed = true;
        }
        ImGui::SetCursorPosX(x_ctrl);
        if (!p.random) {
            changed |= number_box("##v", &p.value, p.min, p.max, ctrl);
        } else {
            const float to_w = ImGui::CalcTextSize("to").x + ImGui::GetStyle().ItemSpacing.x * 2;
            const float half = (ctrl - to_w) * 0.5f;
            ImGui::SetNextItemWidth(half);
            int lo = p.lo, hi = p.hi;
            if (ImGui::InputInt("##lo", &lo, 0)) {
                p.lo = std::clamp(lo, p.min, p.max);
                p.hi = std::max(p.hi, p.lo);
                changed = true;
            }
            ImGui::SameLine();
            ImGui::TextDisabled("to");
            ImGui::SameLine();
            ImGui::SetNextItemWidth(half);
            if (ImGui::InputInt("##hi", &hi, 0)) {
                p.hi = std::clamp(hi, p.min, p.max);
                p.lo = std::min(p.lo, p.hi);
                changed = true;
            }
        }
        break;
    }
    case def::ParamType::Choice: {
        if (p.options.size() <= 3) {
            changed |= pick("choice", p.options, &p.value, ctrl);
        } else {
            std::vector<const char*> labels;
            for (const auto& o : p.options) labels.push_back(o.c_str());
            ImGui::SetNextItemWidth(ctrl);
            changed |= ImGui::Combo("##choice", &p.value, labels.data(), (int)labels.size());
        }
        break;
    }
    case def::ParamType::Toggle: {
        ImGui::SetCursorPosX(x_ctrl + ctrl - ImGui::GetFrameHeight());
        bool on = p.value != 0;
        if (ImGui::Checkbox("##on", &on)) {
            p.value = on ? 1 : 0;
            changed = true;
        }
        break;
    }
    }
    ImGui::PopID();
    return changed;
}

// The parameter a row shows directly: the first one the designer can change,
// placement first (it is what the designer reaches for most).
def::Param* main_param(def::Object& o) {
    for (auto* list : {&o.placement, &o.properties})
        for (auto& p : *list)
            if (p.visible && p.editable && p.type != def::ParamType::Choice) return &p;
    return nullptr;
}

// ── Middle panel: the objects of one category ────────────────────────────────

bool object_row(App& app, int index) {
    def::Object& o = app.def().objects[index];
    ImGui::PushID(o.id.c_str());
    bool changed = false;

    const ImGuiStyle& st = ImGui::GetStyle();
    const float line = ImGui::GetTextLineHeight();
    const float w = ImGui::GetContentRegionAvail().x;
    const float row_h = ImGui::GetFrameHeight() + line * 1.15f;
    const ImVec2 p0 = ImGui::GetCursorScreenPos();
    const bool is_open = app.open.count(o.id) > 0;
    def::Param* main = main_param(o);

    // The other values, in words, under the name.
    std::string summary;
    for (auto* list : {&o.properties, &o.placement})
        for (auto& p : *list)
            if (p.visible && &p != main) {
                if (!summary.empty()) summary += ", ";
                summary += p.label + " " + value_text(p);
            }
    const bool has_details = !summary.empty() || !o.description.empty();

    ImDrawList* dl = ImGui::GetWindowDrawList();
    dl->ChannelsSplit(2);
    dl->ChannelsSetCurrent(1);

    // Icon, name and summary. Clicking them opens the details.
    const float icon = line * 1.5f;
    float main_w = 0.0f, main_label_w = 0.0f;
    if (main) {
        main_label_w = ImGui::CalcTextSize(main->label.c_str()).x;
        if (main->type == def::ParamType::Amount && main->random)
            main_w = ImGui::CalcTextSize(value_text(*main).c_str()).x + st.FramePadding.x;
        else if (main->type == def::ParamType::Toggle)
            main_w = ImGui::GetFrameHeight();
        else
            main_w = std::min(w * 0.4f, ImGui::GetFontSize() * 7.5f);
    }
    const float right_w = main ? main_w + st.ItemSpacing.x * 2 + main_label_w : 0.0f;
    ImGui::InvisibleButton("row", ImVec2(std::max(1.0f, w - right_w), row_h));
    if (ImGui::IsItemClicked() && has_details) {
        if (is_open) app.open.erase(o.id);
        else app.open.insert(o.id);
    }
    tooltip(is_open ? "" : o.description);
    const float cy = p0.y + row_h * 0.5f;
    if (o.layer != def::Layer::None || o.category == def::Category::MainCharacter)
        draw_object_icon(dl, o.look, ImVec2(p0.x + st.FramePadding.x + icon * 0.5f, cy), icon * 0.36f);
    const float tx = p0.x + st.FramePadding.x + icon + st.ItemInnerSpacing.x * 2;
    ImGui::PushFont(ui::fonts().bold, 0.0f);
    dl->AddText(ImVec2(tx, summary.empty() || is_open ? cy - line * 0.5f : cy - line), u32(ui::color::text), o.name.c_str());
    ImGui::PopFont();
    if (!summary.empty() && !is_open) {
        // Cut the summary to the space left, so it never runs under the number box.
        std::string s = summary;
        const float room = w - right_w - (tx - p0.x) - st.ItemSpacing.x;
        while (s.size() > 3 && ImGui::CalcTextSize(s.c_str()).x > room) s.erase(s.size() - 4) += "...";
        dl->AddText(ImVec2(tx, cy), u32(ui::color::faint), s.c_str());
    }

    // The main value, right on the row, with its name before it.
    if (main) {
        ImGui::SetCursorScreenPos(ImVec2(p0.x + w - main_w, cy - ImGui::GetFrameHeight() * 0.5f));
        dl->AddText(ImVec2(p0.x + w - main_w - st.ItemSpacing.x - main_label_w, cy - line * 0.5f),
                    u32(ui::color::faint), main->label.c_str());
        if (main->type == def::ParamType::Amount && main->random) {
            const std::string v = value_text(*main);
            ImGui::SetCursorScreenPos(ImVec2(p0.x + w - ImGui::CalcTextSize(v.c_str()).x - st.FramePadding.x,
                                             cy - line * 0.5f));
            ImGui::TextUnformatted(v.c_str());
            tooltip(main->label + ". Open the row to change it.");
        } else if (main->type == def::ParamType::Toggle) {
            bool on = main->value != 0;
            ImGui::SetCursorScreenPos(ImVec2(p0.x + w - ImGui::GetFrameHeight(), cy - ImGui::GetFrameHeight() * 0.5f));
            if (ImGui::Checkbox("##main", &on)) { main->value = on; changed = true; }
        } else {
            changed |= number_box("##main", &main->value, main->min, main->max, main_w);
            tooltip(main->label + (main->help.empty() ? "" : ": " + main->help));
        }
    }
    ImGui::SetCursorScreenPos(ImVec2(p0.x, p0.y + row_h));

    // Details: the description and every value with its own control.
    if (is_open) {
        ImGui::Indent(st.FramePadding.x + icon + st.ItemInnerSpacing.x * 2);
        muted_wrapped(o.description);
        gap(0.15f);
        for (auto* list : {&o.properties, &o.placement})
            for (auto& p : *list)
                if (&p != main || main->type == def::ParamType::Amount) changed |= param_line(p);
        gap(0.3f);
        ImGui::Unindent(st.FramePadding.x + icon + st.ItemInnerSpacing.x * 2);
    }

    // The row's background, drawn behind it once its height is known.
    const ImVec2 p1(p0.x + w, ImGui::GetCursorScreenPos().y);
    const bool hovered = ImGui::IsMouseHoveringRect(p0, p1) && ImGui::IsWindowHovered(ImGuiHoveredFlags_ChildWindows);
    if (hovered) app.hover_object = index;
    dl->ChannelsSetCurrent(0);
    if (hovered || is_open || app.forced_hover == index)
        dl->AddRectFilled(p0, p1, u32(ui::color::frame, is_open ? 0.55f : 0.35f),
                          ImGui::GetStyle().FrameRounding * 1.5f);
    dl->ChannelsMerge();

    gap(0.25f);
    ImGui::PopID();
    return changed;
}

const CheckResult* result_of(const App& app, const std::string& id) {
    for (const auto& r : app.report.results)
        if (r.id == id) return &r;
    return nullptr;
}

bool goal_panel(App& app) {
    def::GameDefinition& game = app.def();
    bool changed = false;
    const ImGuiStyle& st = ImGui::GetStyle();

    auto condition_line = [&](const char* title, const def::Condition& c, const ImVec4& color) {
        ImGui::AlignTextToFramePadding();
        ImGui::TextColored(color, "%s", title);
        ImGui::SameLine(ImGui::GetFontSize() * 3.6f);
        ImGui::TextUnformatted(c.label.c_str());
    };
    for (const auto& c : game.goal.win) condition_line("Win", c, ui::color::good);
    for (const auto& c : game.goal.lose) condition_line("Lose", c, ui::color::bad);

    gap(0.6f);
    text_bold("Checks");
    muted_wrapped("A level that fails a check is made again with the next ID.");
    gap(0.2f);

    for (auto& check : game.goal.checks) {
        ImGui::PushID(check.id.c_str());
        const ImVec2 p0 = ImGui::GetCursorScreenPos();
        const float w = ImGui::GetContentRegionAvail().x;
        ImDrawList* dl = ImGui::GetWindowDrawList();
        dl->ChannelsSplit(2);
        dl->ChannelsSetCurrent(1);
        gap(0.15f);
        ImGui::Indent(st.FramePadding.x);

        def::Param* enabled = nullptr;
        for (auto& p : check.settings)
            if (p.id == "enabled") enabled = &p;
        const CheckResult* r = result_of(app, check.id);
        const bool on = !check.needs_agents && (!enabled || enabled->value);

        // State dot: passed, failed, or not running.
        const float d = ImGui::GetTextLineHeight() * 0.22f;
        const ImVec2 dp = ImGui::GetCursorScreenPos();
        const ImVec2 dc(dp.x + d, dp.y + ImGui::GetFrameHeight() * 0.5f);
        if (on && r && r->ran) dl->AddCircleFilled(dc, d, u32(r->passed ? ui::color::good : ui::color::bad), 16);
        else dl->AddCircle(dc, d, u32(ui::color::faint), 16, 1.5f);
        ImGui::Dummy(ImVec2(d * 2, 0));
        ImGui::SameLine(0, st.ItemInnerSpacing.x * 2);

        ImGui::AlignTextToFramePadding();
        ImGui::PushFont(ui::fonts().bold, 0.0f);
        ImGui::PushStyleColor(ImGuiCol_Text, check.needs_agents ? ui::color::faint : ui::color::text);
        ImGui::TextUnformatted(check.label.c_str());
        ImGui::PopStyleColor();
        ImGui::PopFont();
        tooltip(check.help);
        if (check.needs_agents) {
            ImGui::SameLine();
            ImGui::TextColored(ui::color::faint, "comes with agents");
        } else if (enabled && enabled->editable) {
            ImGui::SameLine(ImGui::GetCursorPosX() + ImGui::GetContentRegionAvail().x -
                            ImGui::GetFrameHeight() - st.FramePadding.x);
            bool v = enabled->value != 0;
            if (ImGui::Checkbox("##enabled", &v)) {
                enabled->value = v ? 1 : 0;
                changed = true;
            }
            tooltip(v ? "Turn this check off." : "Turn this check on.");
        }
        if (on && r && r->ran) {
            ImGui::PushStyleColor(ImGuiCol_Text, ui::color::faint);
            ImGui::PushTextWrapPos(0.0f);
            ImGui::TextUnformatted(r->reason.c_str());
            ImGui::PopStyleColor();
            // When it fails, say what to change, so the designer does not have to guess.
            if (!r->passed && !check.hint.empty()) ImGui::TextColored(ui::color::warn, "%s", check.hint.c_str());
            ImGui::PopTextWrapPos();
        }
        if (on)
            for (auto& p : check.settings)
                if (p.id != "enabled") changed |= param_line(p, st.FramePadding.x);
        ImGui::Unindent(st.FramePadding.x);
        gap(0.15f);

        // No group around the card: SameLine(x) inside a group adds the group's
        // offset, which would push the controls out of the card.
        const ImVec2 p1(p0.x + w, ImGui::GetCursorScreenPos().y - st.ItemSpacing.y);
        const bool hovered = ImGui::IsMouseHoveringRect(p0, p1) && ImGui::IsWindowHovered(ImGuiHoveredFlags_ChildWindows);
        if (hovered) app.hover_check = check.id;
        dl->ChannelsSetCurrent(0);
        dl->AddRectFilled(p0, p1, u32(ui::color::frame, hovered ? 0.45f : 0.25f), st.FrameRounding * 1.5f);
        dl->ChannelsMerge();
        gap(0.25f);
        ImGui::PopID();
    }

    gap(0.3f);
    changed |= param_line(game.generator.try_limit);
    return changed;
}

void problems(App& app) {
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

// One line under each category's title. The five categories are the tool's,
// so these lines hold for every game.
const char* category_line(def::Category c) {
    switch (c) {
    case def::Category::Environment:   return "The map and the tiles it is made of.";
    case def::Category::MainCharacter: return "The one the player moves.";
    case def::Category::Threat:        return "What hurts the hero or stands in the way.";
    case def::Category::Supplement:    return "What the hero can pick up or use.";
    case def::Category::Goal:          return "Win, lose, and the checks every level must pass.";
    }
    return "";
}

bool draw_panel(App& app) {
    bool changed = false;
    const auto cat = (def::Category)app.category;
    text_bold(def::category_name(cat), 1.35f);
    muted_wrapped(category_line(cat));
    gap(0.6f);
    if (cat == def::Category::Goal) {
        changed |= goal_panel(app);
    } else {
        bool any = false;
        for (int i = 0; i < (int)app.def().objects.size(); ++i)
            if (app.def().objects[i].category == cat) {
                changed |= object_row(app, i);
                any = true;
            }
        if (!any) muted_wrapped("This game has nothing in this category.");
    }
    problems(app);
    return changed;
}

// ── Left strip: the game and its categories ──────────────────────────────────

bool draw_strip(App& app, float panel_left_edge) {
    bool changed = false;
    def::GameDefinition& game = app.def();
    const ImGuiStyle& st = ImGui::GetStyle();

    // The game. With more than one game, clicking its name picks another.
    ImGui::PushFont(ui::fonts().bold, st.FontSizeBase * 1.2f);
    ImGui::TextUnformatted(game.name.c_str());
    ImGui::PopFont();
    if (app.games.size() > 1 && ImGui::IsItemClicked()) ImGui::OpenPopup("games");
    tooltip(game.description);
    if (ImGui::BeginPopup("games")) {
        for (int i = 0; i < (int)app.games.size(); ++i)
            if (ImGui::Selectable(app.games[i].name.c_str(), i == app.game) && i != app.game)
                app.select_game(i);
        ImGui::EndPopup();
    }
    if (!game.level_files.empty()) {
        gap(0.2f);
        int s = app.source == Source::Generator ? 0 : 1;
        if (pick("source", {"Generator", "Files"}, &s, ImGui::GetContentRegionAvail().x)) {
            app.source = s == 0 ? Source::Generator : Source::File;
            changed = true;
        }
        tooltip("Generator makes new levels. Files opens the ready-made levels.");
    }
    gap(1.0f);

    // The categories, each with the icons of what is inside it.
    ImDrawList* dl = ImGui::GetWindowDrawList();
    const float line = ImGui::GetTextLineHeight();
    const float item_h = line * 2.3f;
    for (int c = 0; c < def::kCategoryCount; ++c) {
        const auto cat = (def::Category)c;
        const ImVec2 p = ImGui::GetCursorScreenPos();
        const float w = ImGui::GetContentRegionAvail().x;
        ImGui::PushID(c);
        if (ImGui::InvisibleButton("cat", ImVec2(w, item_h))) app.category = c;
        const bool hovered = ImGui::IsItemHovered();
        ImGui::PopID();
        const bool selected = app.category == c;
        if (selected) {   // joins the panel on its right, like a tab
            dl->AddRectFilled(p, ImVec2(panel_left_edge, p.y + item_h), u32(ui::color::panel),
                              st.FrameRounding * 1.5f, ImDrawFlags_RoundCornersLeft);
        } else if (hovered) {
            dl->AddRectFilled(p, ImVec2(p.x + w, p.y + item_h), u32(ui::color::panel, 0.5f),
                              st.FrameRounding * 1.5f);
        }
        const ImVec4 tc = selected ? ui::color::text : ui::color::muted;
        dl->AddText(ImVec2(p.x + st.FramePadding.x, p.y + (item_h - line) * 0.5f), u32(tc),
                    def::category_name(cat));

        // Icons on the right: the category's objects, or the goal's state.
        float x = p.x + w - st.FramePadding.x;
        const float r = line * 0.3f;
        const float cy = p.y + item_h * 0.5f;
        if (cat == def::Category::Goal) {
            const bool ok = app.report.passed;
            dl->AddCircleFilled(ImVec2(x - r, cy), r, u32(ok ? ui::color::good : ui::color::bad), 16);
        } else {
            int shown = 0;
            for (int i = (int)game.objects.size() - 1; i >= 0 && shown < 3; --i) {
                const auto& o = game.objects[i];
                if (o.category != cat) continue;
                if (o.layer == def::Layer::None && o.category != def::Category::MainCharacter) continue;
                draw_object_icon(dl, o.look, ImVec2(x - r, cy), r, selected ? 255 : 170);
                x -= r * 2 + st.ItemInnerSpacing.x;
                ++shown;
            }
        }
    }

    // Reset sits at the bottom of the strip.
    const float reset_h = ImGui::GetFrameHeight();
    ImGui::SetCursorPosY(std::max(ImGui::GetCursorPosY(), ImGui::GetWindowHeight() - reset_h - st.WindowPadding.y));
    ImGui::SetCursorPosX(ImGui::GetCursorPosX() - st.FramePadding.x);
    if (ui::subtle_button("Reset all values")) {
        game = app.defaults[app.game];
        changed = true;
    }
    tooltip("Puts every value back to what the game started with.");
    return changed;
}

// ── Right: actions, checks and the level ─────────────────────────────────────

def::CheckKind kind_of(const def::GameDefinition& game, const std::string& id) {
    for (const auto& c : game.goal.checks)
        if (c.id == id) return c.kind;
    return def::CheckKind::Connectivity;
}

// Generate, ID, file choice on the left; Play on the right.
bool draw_actions(App& app) {
    bool changed = false;
    const ImGuiStyle& st = ImGui::GetStyle();
    const float big = ImGui::GetFontSize() * 11.0f;
    if (app.source == Source::Generator) {
        if (ui::primary_button("Generate new level", ImVec2(big, 0))) {
            app.seed = random_seed();
            changed = true;
        }
        tooltip("Makes a new level with a new ID. The G key does the same.");
        ImGui::SameLine(0, ImGui::GetFontSize());
        ImGui::AlignTextToFramePadding();
        ImGui::TextDisabled("ID");
        ImGui::SameLine();
        ImGui::SetNextItemWidth(ImGui::GetFontSize() * 5.0f);
        changed |= ImGui::InputScalar("##id", ImGuiDataType_U32, &app.seed);
        tooltip("Every level has an ID. Type an ID to get the same level back.");
    } else {
        std::vector<const char*> names;
        for (const auto& f : app.def().level_files) names.push_back(f.c_str());
        ImGui::SetNextItemWidth(big);
        changed |= ImGui::Combo("##file", &app.file, names.data(), (int)names.size());
        tooltip("A ready-made level. The checks still run on it.");
    }

    // Play controls, right-aligned.
    const float bw = ImGui::CalcTextSize("Restart").x + st.FramePadding.x * 2;
    const float right_w = app.playing ? bw * 2 + st.ItemSpacing.x : bw;
    ImGui::SameLine(ImGui::GetCursorPosX() + ImGui::GetContentRegionAvail().x - right_w);
    const bool can_play = !app.report.level.empty();
    if (app.playing) {
        if (ImGui::Button("Restart", ImVec2(bw, 0))) app.start_play();
        ImGui::SameLine();
        if (ImGui::Button("Stop", ImVec2(bw, 0))) app.playing = false;
    } else {
        if (!can_play) ImGui::BeginDisabled();
        if (ui::primary_button("Play", ImVec2(bw, 0))) app.start_play();
        if (!can_play) ImGui::EndDisabled();
        tooltip("Play this level yourself with the arrow keys or W, A, S, D.");
    }
    return changed;
}

// One line under the actions: the check results as chips, or the play stats.
void draw_status(App& app) {
    const GenerationReport& r = app.report;
    if (app.playing) {
        const rules::State& s = app.play;
        const def::GameDefinition& game = app.def();
        ImDrawList* dl = ImGui::GetWindowDrawList();
        for (int i = 0; i < (int)s.stats.size(); ++i) {
            const int max = game.stat_index(game.stats[i].max_stat);
            const bool is_limit = [&] {
                for (const auto& st2 : game.stats) if (st2.max_stat == game.stats[i].id) return true;
                return false;
            }();
            if (is_limit) continue;   // shown as the end of another stat's bar
            ImGui::AlignTextToFramePadding();
            ImGui::TextDisabled("%s", game.stats[i].label.c_str());
            ImGui::SameLine();
            if (max >= 0) {
                const float bw = ImGui::GetFontSize() * 9.0f, bh = ImGui::GetFrameHeight() * 0.5f;
                const ImVec2 p = ImGui::GetCursorScreenPos();
                const float y = p.y + (ImGui::GetFrameHeight() - bh) * 0.5f;
                const float f = s.stats[max] > 0 ? std::clamp((float)s.stats[i] / s.stats[max], 0.0f, 1.0f) : 0.0f;
                const ImVec4 col = f > 0.5f ? ui::color::good : f > 0.25f ? ui::color::warn : ui::color::bad;
                dl->AddRectFilled(ImVec2(p.x, y), ImVec2(p.x + bw, y + bh), u32(ui::color::frame), bh * 0.5f);
                if (f > 0) dl->AddRectFilled(ImVec2(p.x, y), ImVec2(p.x + bw * f, y + bh), u32(col), bh * 0.5f);
                ImGui::Dummy(ImVec2(bw, ImGui::GetFrameHeight()));
                ImGui::SameLine();
                ImGui::AlignTextToFramePadding();
                ImGui::Text("%d / %d", s.stats[i], s.stats[max]);
            } else {
                ImGui::PushFont(ui::fonts().bold, 0.0f);
                ImGui::Text("%d", s.stats[i]);
                ImGui::PopFont();
            }
            ImGui::SameLine(0, ImGui::GetFontSize() * 1.4f);
        }
        ImGui::AlignTextToFramePadding();
        ImGui::TextDisabled("Turn %d", s.turn);
        if (s.result != rules::Result::Playing) {
            ImGui::SameLine(0, ImGui::GetFontSize() * 1.4f);
            const bool won = s.result == rules::Result::Won;
            chip(won ? "Won" : "Lost", won ? ui::color::good : ui::color::bad, true);
            if (!app.log.empty()) tooltip(app.log.back().text);
        }
        return;
    }

    bool first = true;
    for (const auto& res : r.results) {
        if (!res.ran) continue;
        if (!first) ImGui::SameLine(0, ImGui::GetStyle().ItemSpacing.x);
        first = false;
        std::string text = res.label;
        const def::CheckKind kind = kind_of(app.def(), res.id);
        if (kind == def::CheckKind::Distance && res.value >= 0) text += ": " + std::to_string(res.value) + " steps";
        if (kind == def::CheckKind::ThreatsOnWay && res.value >= 0) text += ": " + std::to_string(res.value);
        chip(text, res.passed ? ui::color::good : ui::color::bad, true);
        if (ImGui::IsItemHovered()) app.hover_check = res.id;
        std::string tip = res.reason;
        if (!res.passed)
            for (const auto& c : app.def().goal.checks)
                if (c.id == res.id && !c.hint.empty()) tip += "\n" + c.hint;
        tooltip(tip);
    }
    if (app.source == Source::File) {
        ImGui::SameLine(0, ImGui::GetFontSize());
        ImGui::AlignTextToFramePadding();
        ImGui::TextDisabled("A ready-made level, so counts do not change it.");
    } else {
        ImGui::SameLine(0, ImGui::GetFontSize());
        if (r.passed) {
            ImGui::AlignTextToFramePadding();
            if (r.tries > 1) ImGui::TextDisabled("found on try %d", r.tries);
        } else {
            chip("No level passed in " + std::to_string(r.try_limit) + " tries", ui::color::warn, false);
            std::string tip;
            for (const auto& f : r.failures)
                tip += f.label + " failed in " + std::to_string(f.count) + " of " +
                       std::to_string(r.tries) + " tries. " + f.hint + "\n";
            tooltip(tip + "The map shows the level of your ID.");
        }
    }
}

void draw_canvas(App& app) {
    bool changed = draw_actions(app);
    gap(0.2f);
    draw_status(app);
    gap(0.3f);

    MapMarks marks;
    marks.highlight = app.forced_hover >= 0 ? app.forced_hover : app.hover_object;
    if (app.playing) {
        marks.hero = app.play.hero;
        marks.removed = app.play.removed;
        const double now = ImGui::GetTime();
        for (size_t i = 0; i < app.popups.size(); ++i) {
            app.popups[i].age = (float)((now - app.popup_start[i]) / 1.1);
            if (app.popups[i].age < 1.0f) marks.popups.push_back(app.popups[i]);
        }
        if (marks.popups.empty()) {   // all faded
            app.popups.clear();
            app.popup_start.clear();
        }
    }
    for (const auto& res : app.report.results) {
        if (!res.ran) continue;
        const def::CheckKind kind = kind_of(app.def(), res.id);
        if (kind == def::CheckKind::Connectivity && !res.passed)
            marks.bad.insert(marks.bad.end(), res.cells.begin(), res.cells.end());
        // A path appears while its check is pointed at, in the chips or the Goal panel.
        if (kind != def::CheckKind::Connectivity && app.hover_check == res.id) marks.path = res.cells;
    }
    draw_level(app.def(), app.report.level, std::max(50.0f, ImGui::GetContentRegionAvail().y), marks);

    if (changed) app.generate();
}

void handle_keys(App& app) {
    if (ImGui::GetIO().WantTextInput) return;
    if (!app.playing) {
        if (app.source == Source::Generator && ImGui::IsKeyPressed(ImGuiKey_G, false)) {
            app.seed = random_seed();
            app.generate();
        }
        return;
    }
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

void draw_ui(App& app, float scale) {
    app.watch_script();
    handle_keys(app);
    // The panels set what the pointer is on, and the map, drawn after them in
    // the same frame, answers it.
    app.hover_object = -1;
    app.hover_check.clear();

    const ImGuiViewport* vp = ImGui::GetMainViewport();
    ImGui::SetNextWindowPos(vp->WorkPos);
    ImGui::SetNextWindowSize(vp->WorkSize);
    const float pad = 12 * scale;
    ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(pad, pad));
    ImGui::Begin(kTitle, nullptr,
                 ImGuiWindowFlags_NoDecoration | ImGuiWindowFlags_NoMove |
                 ImGuiWindowFlags_NoSavedSettings | ImGuiWindowFlags_NoBringToFrontOnFocus);
    ImGui::PopStyleVar();

    bool changed = false;
    const float strip_w = 170.0f * scale, panel_w = 360.0f * scale;
    const float panel_left = ImGui::GetCursorScreenPos().x + strip_w;

    ImGui::PushStyleColor(ImGuiCol_ChildBg, ImVec4(0, 0, 0, 0));
    ImGui::BeginChild("strip", ImVec2(strip_w, 0), ImGuiChildFlags_None, ImGuiWindowFlags_NoScrollbar);
    ImGui::Dummy(ImVec2(0, pad * 0.2f));
    changed |= draw_strip(app, panel_left);
    ImGui::EndChild();
    ImGui::PopStyleColor();

    ImGui::SameLine(0, 0);
    ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(pad * 1.3f, pad * 1.3f));
    ImGui::BeginChild("panel", ImVec2(panel_w, 0), ImGuiChildFlags_AlwaysUseWindowPadding);
    ImGui::PopStyleVar();
    changed |= draw_panel(app);
    ImGui::EndChild();

    ImGui::SameLine(0, pad);
    ImGui::PushStyleColor(ImGuiCol_ChildBg, ui::color::canvas);
    ImGui::BeginChild("canvas", ImVec2(0, 0), ImGuiChildFlags_AlwaysUseWindowPadding,
                      ImGuiWindowFlags_NoScrollbar | ImGuiWindowFlags_NoScrollWithMouse);
    draw_canvas(app);
    ImGui::EndChild();
    ImGui::PopStyleColor();

    ImGui::End();
    if (changed) app.generate();
}

}  // namespace

int main(int argc, char** argv) {
    std::string snapshot, moves, open_id, hover_id;
    uint32_t seed = 42;
    int tab = -1, level_file = -1;
    for (int i = 1; i < argc; ++i) {
        const std::string arg = argv[i];
        if (arg == "--seed" && i + 1 < argc) seed = (uint32_t)std::stoul(argv[++i]);
        else if (arg == "--snapshot" && i + 1 < argc) snapshot = argv[++i];
        else if (arg == "--tab" && i + 1 < argc) tab = std::stoi(argv[++i]);
        else if (arg == "--level" && i + 1 < argc) level_file = std::stoi(argv[++i]);
        else if (arg == "--moves" && i + 1 < argc) moves = argv[++i];
        else if (arg == "--open" && i + 1 < argc) open_id = argv[++i];
        else if (arg == "--hover" && i + 1 < argc) hover_id = argv[++i];
    }

    App app;
    app.games = all_games();
    app.defaults = app.games;
    app.seed = seed;
    for (const auto& game : app.games)
        for (const auto& problem : def::validate(game))
            std::fprintf(stderr, "Definition problem: %s\n", problem.c_str());
    if (tab >= 0 && tab < def::kCategoryCount) app.category = tab;
    if (!open_id.empty()) app.open.insert(open_id);
    app.select_game(0);
    if (!hover_id.empty()) app.forced_hover = app.def().object_index(hover_id);
    if (level_file >= 0 && level_file < (int)app.def().level_files.size()) {
        app.source = Source::File;
        app.file = level_file;
        app.generate();
    }
    if (!app.generator.error().empty()) std::fprintf(stderr, "%s\n", app.generator.error().c_str());

    if (!SDL_Init(SDL_INIT_VIDEO)) {
        std::fprintf(stderr, "SDL_Init failed: %s\n", SDL_GetError());
        return 1;
    }
    const float scale = SDL_GetDisplayContentScale(SDL_GetPrimaryDisplay());
    SDL_Window* window = SDL_CreateWindow(kTitle, (int)(1320 * scale), (int)(840 * scale),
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
    SDL_SetWindowMinimumSize(window, (int)(1080 * scale), (int)(640 * scale));
    SDL_SetWindowPosition(window, SDL_WINDOWPOS_CENTERED, SDL_WINDOWPOS_CENTERED);
    SDL_ShowWindow(window);

    IMGUI_CHECKVERSION();
    ImGui::CreateContext();
    ImGuiIO& io = ImGui::GetIO();
    io.IniFilename = nullptr;   // no imgui.ini next to the tool
    ui::setup(ASSET_DIR, scale);
    ImGui_ImplSDL3_InitForSDLRenderer(window, renderer);
    ImGui_ImplSDLRenderer3_Init(renderer);

    if (!moves.empty()) {
        app.start_play();
        for (char c : moves) {
            if (c == 'U') app.move(rules::Dir::Up);
            if (c == 'D') app.move(rules::Dir::Down);
            if (c == 'L') app.move(rules::Dir::Left);
            if (c == 'R') app.move(rules::Dir::Right);
        }
    }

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
        draw_ui(app, scale);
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
