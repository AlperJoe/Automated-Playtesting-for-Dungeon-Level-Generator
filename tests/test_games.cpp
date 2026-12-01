#include "test_games.hpp"

using namespace def;

namespace {

Object ground(const char* id, char symbol, std::vector<std::string> tags, bool blocks) {
    Object o;
    o.id = id;
    o.name = id;
    o.category = Category::Environment;
    o.layer = Layer::Ground;
    o.symbol = symbol;
    o.blocks = blocks;
    o.generator_tags = std::move(tags);
    return o;
}

Object thing(const char* id, char symbol, Category category, const char* tag) {
    Object o;
    o.id = id;
    o.name = id;
    o.category = category;
    o.layer = Layer::Thing;
    o.symbol = symbol;
    o.generator_tags = {tag};
    return o;
}

}  // namespace

GameDefinition bsp_test_definition() {
    GameDefinition g;
    g.id = "bsp_test";
    g.name = "BSP test";

    // The order matters when a tile has several tags: the first object wins.
    // It matches the playtester before the tool work: door, wall, floor, and
    // spawn, exit, player, enemy, item.
    Object floor = ground("floor", '.', {"level.F", "level.O"}, false);
    floor.default_ground = true;
    Object player = thing("player", '@', Category::MainCharacter, "entities.P");
    player.hero_start = true;

    g.objects = {
        ground("door", '+', {"level.D"}, false),
        ground("wall", '#', {"level.W"}, true),
        floor,
        thing("spawn", 's', Category::Environment, "entities.S"),
        thing("exit", 'X', Category::Environment, "entities.E"),
        player,
        thing("enemy", 'e', Category::Threat, "entities.N"),
        thing("item", 'i', Category::Supplement, "entities.I"),
    };

    g.goal.win = {{ConditionKind::OnObject, "exit", "", 0, "Reach the exit."}};
    Check connectivity;
    connectivity.id = "connectivity";
    connectivity.label = "Connectivity";
    connectivity.kind = CheckKind::Connectivity;
    g.goal.checks = {connectivity};

    g.generator.script = "roguelike.lvs";
    g.generator.try_limit = number("tries", "Tries", 1, 1, 1);
    return g;
}
