#include "core/level/level_file.hpp"

#include <fstream>
#include <sstream>
#include <vector>

LevelLoad parse_level(const def::GameDefinition& game, const std::string& text) {
    LevelLoad out;

    // Rows of the file. '\r' is dropped, because Git on Windows may add it.
    std::vector<std::string> rows;
    std::string row;
    for (char c : text + "\n") {
        if (c == '\r') continue;
        if (c == '\n') {
            if (!row.empty()) rows.push_back(row);
            row.clear();
        } else {
            row += c;
        }
    }
    if (rows.empty()) {
        out.error = "The file has no rows.";
        return out;
    }

    const int width = (int)rows[0].size();
    for (int y = 0; y < (int)rows.size(); ++y)
        if ((int)rows[y].size() != width) {
            out.error = "Row " + std::to_string(y + 1) + " has " + std::to_string(rows[y].size()) +
                        " characters, but row 1 has " + std::to_string(width) + ".";
            return out;
        }

    const int ground = game.default_ground();
    out.level.resize(width, (int)rows.size());
    for (int y = 0; y < out.level.height; ++y) {
        for (int x = 0; x < width; ++x) {
            const char c = rows[y][x];
            const int obj = game.object_by_symbol(c);
            if (obj < 0) {
                out.error = "Row " + std::to_string(y + 1) + ", column " + std::to_string(x + 1) +
                            ": unknown symbol '" + std::string(1, c) + "'.";
                return out;
            }
            const int i = out.level.cell(x, y);
            if (game.objects[obj].layer == def::Layer::Ground) {
                out.level.ground[i] = obj;
            } else {
                out.level.ground[i] = ground;
                out.level.thing[i] = obj;
            }
        }
    }
    return out;
}

LevelLoad load_level_file(const def::GameDefinition& game, const std::string& path) {
    std::ifstream file(path, std::ios::binary);
    if (!file) {
        LevelLoad out;
        out.error = "Cannot open " + path + ".";
        return out;
    }
    std::stringstream ss;
    ss << file.rdbuf();
    return parse_level(game, ss.str());
}
