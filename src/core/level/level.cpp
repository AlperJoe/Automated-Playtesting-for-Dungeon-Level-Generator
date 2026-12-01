#include "core/level/level.hpp"

void Level::resize(int w, int h) {
    width = w;
    height = h;
    ground.assign((size_t)w * h, -1);
    thing.assign((size_t)w * h, -1);
}

int Level::count(int object) const {
    if (object < 0) return 0;
    int n = 0;
    for (size_t i = 0; i < ground.size(); ++i)
        n += (ground[i] == object) + (thing[i] == object);
    return n;
}

int Level::find(int object) const {
    if (object < 0) return -1;
    for (int i = 0; i < (int)ground.size(); ++i)
        if (ground[i] == object || thing[i] == object) return i;
    return -1;
}

std::string to_text(const def::GameDefinition& game, const Level& level) {
    std::string text;
    for (int y = 0; y < level.height; ++y) {
        for (int x = 0; x < level.width; ++x) {
            const int i = level.cell(x, y);
            char c = '-';
            if (level.ground[i] >= 0 && game.objects[level.ground[i]].symbol)
                c = game.objects[level.ground[i]].symbol;
            if (level.thing[i] >= 0 && game.objects[level.thing[i]].symbol)
                c = game.objects[level.thing[i]].symbol;
            text += c;
        }
        text += '\n';
    }
    return text;
}
