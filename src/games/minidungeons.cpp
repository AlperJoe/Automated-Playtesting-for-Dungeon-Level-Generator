// MiniDungeons, from Liapis, Holmgard, Yannakakis and Togelius (2015),
// "Procedural Personas as Critics for Dungeon Generation".
//
// The rules follow the paper and the game code of the MiniDungeons 1
// repository (github.com/sentientdesigns/minidungeons): the hero starts with
// 40 HP, a monster deals 5 to 14 damage and dies, a potion heals 10 up to
// 40, a treasure adds 1. The symbols are the characters of that repository's
// level files. The generator limits come from measuring its 11 levels.

#include "games/games.hpp"

using namespace def;

GameDefinition minidungeons() {
    GameDefinition g;
    g.id = "minidungeons";
    g.name = "MiniDungeons";
    g.description = "A turn-based dungeon on a small grid. The hero walks from the entrance "
                    "to the exit, fighting monsters, collecting treasure and drinking potions.";

    // ── Environment ───────────────────────────────────────────────────────────
    Object map;
    map.id = "map";
    map.name = "Map";
    map.description = "The size of the level in tiles. The paper levels are 12 by 12.";
    map.category = Category::Environment;
    map.properties = {
        bound(number("width", "Width", 12, 8, 20, "Tiles from left to right."), "map_width"),
        bound(number("height", "Height", 12, 8, 20, "Tiles from top to bottom."), "map_height"),
    };

    Object floor;
    floor.id = "floor";
    floor.name = "Floor";
    floor.description = "An empty tile the hero can walk on.";
    floor.category = Category::Environment;
    floor.layer = Layer::Ground;
    floor.symbol = '.';
    floor.look = {0x363E54, Shape::Fill};
    floor.default_ground = true;
    floor.generator_tags = {"level.floor"};

    Object wall;
    wall.id = "wall";
    wall.name = "Wall";
    wall.description = "Blocks movement.";
    wall.category = Category::Environment;
    wall.layer = Layer::Ground;
    wall.symbol = '#';
    wall.look = {0x0D1018, Shape::Fill};
    wall.blocks = true;
    wall.generator_tags = {"level.wall"};
    wall.placement = {
        bound(amount_range("count", "Walls", 54, 76, 0, 200,
                           "How many tiles are walls. With Random, each level picks a number "
                           "in the range. The paper levels have 54 to 76 walls out of 144 tiles."),
              "walls"),
    };

    Object entrance;
    entrance.id = "entrance";
    entrance.name = "Entrance";
    entrance.description = "The hero starts here.";
    entrance.category = Category::Environment;
    entrance.layer = Layer::Thing;
    entrance.symbol = 'E';
    entrance.look = {0x7CC576, Shape::Circle};
    entrance.hero_start = true;
    entrance.generator_tags = {"entities.entrance"};
    entrance.placement = {fixed(number("count", "Count", 1, 1, 1, "A level has one entrance."))};

    Object exit;
    exit.id = "exit";
    exit.name = "Exit";
    exit.description = "Reaching it wins the level.";
    exit.category = Category::Environment;
    exit.layer = Layer::Thing;
    exit.symbol = 'X';
    exit.look = {0xB392F0, Shape::Diamond};
    exit.generator_tags = {"entities.exit"};
    exit.placement = {fixed(number("count", "Count", 1, 1, 1, "A level has one exit."))};

    // ── Main character ────────────────────────────────────────────────────────
    Object hero;
    hero.id = "hero";
    hero.name = "Hero";
    hero.description = "Starts at the entrance and moves one tile per turn.";
    hero.category = Category::MainCharacter;
    hero.look = {0xA8F0A0, Shape::Circle};
    hero.properties = {
        number("hp", "Start HP", 40, 1, 100, "The hero's hit points at the start. At 0 the hero dies."),
        number("max_hp", "Max HP", 40, 1, 100, "Potions cannot heal the hero above this."),
        fixed(choice("moves", "Movement", {"1 tile, 4 directions"}, 0,
                     "Each turn the hero moves one tile up, down, left or right.")),
    };

    // ── Threat ────────────────────────────────────────────────────────────────
    Object monster;
    monster.id = "monster";
    monster.name = "Monster";
    monster.description = "Does not move. When the hero steps on it, it deals damage and dies.";
    monster.category = Category::Threat;
    monster.layer = Layer::Thing;
    monster.symbol = 'm';
    monster.look = {0xE5534B, Shape::Triangle};
    monster.generator_tags = {"entities.monster"};
    monster.properties = {
        amount_range("damage", "Damage", 5, 14, 0, 40,
                     "The damage a monster deals when the hero steps on it. The paper uses a "
                     "random number from 5 to 14."),
    };
    monster.behaviors = {{Trigger::OnEnter, {change_stat("hp", "damage", -1), remove_self()}}};
    monster.placement = {
        bound(number("count", "Count", 8, 0, 20, "How many monsters the level has. The paper levels have 8."),
              "monsters"),
    };

    // ── Supplement / items ────────────────────────────────────────────────────
    Object treasure;
    treasure.id = "treasure";
    treasure.name = "Treasure";
    treasure.description = "Picked up when the hero steps on it. It only raises the treasure count.";
    treasure.category = Category::Supplement;
    treasure.layer = Layer::Thing;
    treasure.symbol = 'r';
    treasure.look = {0xF2C14E, Shape::Square};
    treasure.generator_tags = {"entities.treasure"};
    treasure.properties = {fixed(number("value", "Value", 1, 1, 1, "Each treasure adds 1 to the count."))};
    treasure.behaviors = {{Trigger::OnEnter, {change_stat("treasures", "value"), remove_self()}}};
    treasure.placement = {
        bound(number("count", "Count", 7, 0, 20, "How many treasures the level has. The paper levels have 7."),
              "treasures"),
    };

    Object potion;
    potion.id = "potion";
    potion.name = "Potion";
    potion.description = "Drunk when the hero steps on it. It heals, up to Max HP.";
    potion.category = Category::Supplement;
    potion.layer = Layer::Thing;
    potion.symbol = 'p';
    potion.look = {0x5CC8E6, Shape::Circle};
    potion.generator_tags = {"entities.potion"};
    potion.properties = {number("heal", "Heal", 10, 0, 40, "How much HP a potion gives back.")};
    potion.behaviors = {{Trigger::OnEnter, {change_stat("hp", "heal"), remove_self()}}};
    potion.placement = {
        bound(number("count", "Count", 4, 0, 20, "How many potions the level has. The paper levels have 4."),
              "potions"),
    };

    g.objects = {map, floor, wall, entrance, exit, hero, monster, treasure, potion};

    g.stats = {
        {"hp", "HP", "hero", "hp", "max_hp"},
        {"max_hp", "Max HP", "hero", "max_hp", ""},
        {"treasures", "Treasures", "", "", ""},
    };

    // ── Goal ──────────────────────────────────────────────────────────────────
    g.goal.win = {{ConditionKind::OnObject, "exit", "", 0, "The hero reaches the exit."}};
    g.goal.lose = {{ConditionKind::StatAtMost, "", "hp", 0, "The hero's HP drops to 0."}};

    Check connectivity;
    connectivity.id = "connectivity";
    connectivity.label = "Connectivity";
    connectivity.help = "Every monster, treasure, potion and the exit can be reached from the entrance.";
    connectivity.hint = "Lower the number of walls.";
    connectivity.kind = CheckKind::Connectivity;
    connectivity.settings = {fixed(toggle("enabled", "On", true, "Always on."))};

    Check distance;
    distance.id = "distance";
    distance.label = "Entrance to exit";
    distance.help = "The shortest path from the entrance to the exit must be at least this many "
                    "steps. In the paper levels it is 14 to 34.";
    distance.hint = "Lower the minimum distance, lower the number of walls, or make the map bigger.";
    distance.kind = CheckKind::Distance;
    distance.settings = {
        toggle("enabled", "On", true),
        number("min", "At least", 14, 1, 60, "The shortest path must have at least this many steps."),
    };

    Check threats;
    threats.id = "threats_on_way";
    threats.label = "Monsters on the way";
    threats.help = "The fewest monsters the hero must fight to reach the exit. "
                   "In the paper levels it is 0 to 4.";
    threats.hint = "Change the number of monsters, or widen the allowed range.";
    threats.kind = CheckKind::ThreatsOnWay;
    threats.settings = {
        toggle("enabled", "On", false),
        number("min", "At least", 0, 0, 20),
        number("max", "At most", 4, 0, 20),
    };

    Check survival;
    survival.id = "survival";
    survival.label = "Survival";
    survival.help = "A hero that only tries to reach the exit survives even when every monster "
                    "deals its highest damage. Comes with agents.";
    survival.kind = CheckKind::Survival;
    survival.needs_agents = true;

    Check test_goals;
    test_goals.id = "test_goals";
    test_goals.label = "Test goals";
    test_goals.help = "Goals the designer picks, for example \"collect 2 treasures and reach the "
                      "exit\". Agents test whether they can be reached. Comes with agents.";
    test_goals.kind = CheckKind::TestGoals;
    test_goals.needs_agents = true;

    g.goal.checks = {connectivity, distance, threats, survival, test_goals};

    // ── Generator and level files ─────────────────────────────────────────────
    g.generator.script = "minidungeons.lvs";
    g.generator.try_limit = number("tries", "Tries", 50, 1, 500,
                                   "How many seeds to try before giving up. Each try makes a new "
                                   "level and runs the checks.");

    g.level_dir = "minidungeons";
    for (int i = 0; i <= 10; ++i) g.level_files.push_back("map" + std::to_string(i) + ".txt");
    return g;
}

std::vector<GameDefinition> all_games() {
    return {minidungeons()};
}
