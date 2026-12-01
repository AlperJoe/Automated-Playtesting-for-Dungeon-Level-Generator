#pragma once
#include <cstdint>
#include <string>
#include <vector>

// Part 1: a game as pure data.
//
// A definition holds everything that is specific to one game: its objects,
// their values, what they do, how the generator places them, and the goal.
// The programmer writes one definition per game. Every other part of the tool
// only reads definitions, so the rest of the code has no game-specific code.
//
// Which values the designer can see and change is decided here, per value,
// with the `visible` and `editable` flags. The tool itself fixes nothing.

namespace def {

// The tabs the designer sees.
enum class Category { Environment, MainCharacter, Threat, Supplement, Goal };
constexpr int kCategoryCount = 5;
const char* category_name(Category c);

// ── Parameter: one setting ────────────────────────────────────────────────────

enum class ParamType {
    Number,   // one number
    Amount,   // a fixed number or a random range; the designer can switch
    Choice,   // one of a list of options (value is the option's index)
    Toggle,   // on or off (value is 0 or 1)
};

struct Param {
    std::string id;
    std::string label;
    std::string help;
    ParamType   type = ParamType::Number;

    int  value  = 0;       // Number, Choice, Toggle; Amount when fixed
    bool random = false;   // Amount: true means the range lo..hi
    int  lo = 0, hi = 0;   // Amount: the random range
    int  min = 0, max = 100;           // limits for the designer's controls
    std::vector<std::string> options;  // Choice

    bool visible  = true;  // the designer can see it
    bool editable = true;  // the designer can change it

    // The generator parameter this value sets, or empty. A Number, Choice or
    // Toggle sets `generator_param`. An Amount sets `<name>_min` and
    // `<name>_max` (both equal when it is fixed).
    std::string generator_param;
};

Param number(std::string id, std::string label, int value, int min, int max,
             std::string help = {});
Param amount_fixed(std::string id, std::string label, int value, int min, int max,
                   std::string help = {});
Param amount_range(std::string id, std::string label, int lo, int hi, int min, int max,
                   std::string help = {});
Param toggle(std::string id, std::string label, bool on, std::string help = {});
Param choice(std::string id, std::string label, std::vector<std::string> options,
             int index, std::string help = {});

// Chainable setters, so a definition reads like a list.
Param fixed(Param p);                          // visible, not editable
Param hidden(Param p);                         // not visible, not editable
Param bound(Param p, std::string generator_param);

// ── Object: one kind of thing ─────────────────────────────────────────────────

enum class Shape {
    Fill,       // fills the whole tile (ground)
    Circle,
    Diamond,
    Triangle,
    Square,
    None,       // not drawn
};

struct Look {
    uint32_t color = 0x808080;      // 0xRRGGBB
    Shape    shape = Shape::Fill;
};

// Where an object lives on the map.
enum class Layer {
    None,     // not on the map (for example the hero or the map itself)
    Ground,   // the tile itself (for example floor or wall)
    Thing,    // something standing on a tile (for example a monster)
};

enum class Trigger { OnEnter };            // the hero enters the object's tile

enum class EffectKind {
    ChangeStat,   // stat += sign * value of the object's parameter `param`
    Remove,       // the object disappears from the map
};

struct Effect {
    EffectKind  kind  = EffectKind::Remove;
    std::string stat;          // ChangeStat
    std::string param;         // ChangeStat: id of one of the object's properties
    int         sign  = +1;    // ChangeStat: +1 adds, -1 subtracts
};

struct Behavior {
    Trigger             trigger = Trigger::OnEnter;
    std::vector<Effect> effects;
};

Effect change_stat(std::string stat, std::string param, int sign = +1);
Effect remove_self();

struct Object {
    std::string id;
    std::string name;
    std::string description;      // what it does, in words, for the designer
    Category    category = Category::Environment;
    Layer       layer    = Layer::None;
    char        symbol   = 0;      // its character in level files, or 0
    Look        look;

    bool blocks         = false;   // blocks movement
    bool hero_start     = false;   // the hero starts on this object's tile
    bool default_ground = false;   // the ground under a Thing read from a file

    std::vector<Param>    properties;
    std::vector<Behavior> behaviors;
    std::vector<Param>    placement;

    // The generator tags that produce this object, qualified by their tagset,
    // for example "level.wall". Ground objects are read from the generator's
    // ground grid, Thing objects from its thing grid. When a tile matches
    // several objects, the first one in the definition wins.
    std::vector<std::string> generator_tags;
};

// ── Stat: a counter the main character carries ────────────────────────────────

struct Stat {
    std::string id;
    std::string label;
    std::string start_object;   // object whose property gives the start value
    std::string start_param;    // that property's id; empty means start at 0
    std::string max_stat;       // another stat that is this stat's upper limit
};

// ── Goal: when the game ends, and how levels are checked ──────────────────────

enum class ConditionKind {
    OnObject,     // the hero stands on a tile with this object
    StatAtMost,   // stat <= value
    StatAtLeast,  // stat >= value
};

struct Condition {
    ConditionKind kind = ConditionKind::OnObject;
    std::string   object;
    std::string   stat;
    int           value = 0;
    std::string   label;
};

enum class CheckKind {
    Connectivity,   // every Thing can be reached from the hero's start
    Distance,       // shortest path from start to the win object, at least `min`
    ThreatsOnWay,   // Threat objects that must be stepped on to win, in min..max
    Survival,       // needs agents
    TestGoals,      // needs agents
};

struct Check {
    std::string        id;
    std::string        label;
    std::string        help;
    std::string        hint;              // what to change when it fails
    CheckKind          kind = CheckKind::Connectivity;
    std::vector<Param> settings;          // "enabled" and the check's limits
    bool               needs_agents = false;
};

struct Goal {
    std::vector<Condition> win;
    std::vector<Condition> lose;
    std::vector<Check>     checks;
};

// ── Generator and level files ─────────────────────────────────────────────────

struct Generator {
    std::string script;                    // LevelScript file, relative to the scripts folder
    std::string ground_grid = "level";     // the script's grid for Ground objects
    std::string thing_grid  = "entities";  // the script's grid for Thing objects
    Param       try_limit;                 // how many seeds the generation loop tries
};

// ── The game ──────────────────────────────────────────────────────────────────

struct GameDefinition {
    std::string id;
    std::string name;
    std::string description;

    std::vector<Object> objects;
    std::vector<Stat>   stats;
    Goal                goal;
    Generator           generator;

    std::string              level_dir;     // ready-made level files, relative to the levels folder
    std::vector<std::string> level_files;

    // Lookups. They return -1 or nullptr when nothing matches.
    int           object_index(const std::string& id) const;
    int           object_by_symbol(char symbol) const;
    const Object* object(const std::string& id) const;
    Object*       object(const std::string& id);
    int           stat_index(const std::string& id) const;
    int           default_ground() const;
    int           hero_start_object() const;
    const Param*  find_param(const std::string& object_id, const std::string& param_id) const;
    Param*        check_setting(const std::string& check_id, const std::string& param_id);
    const Param*  check_setting(const std::string& check_id, const std::string& param_id) const;
};

// Problems a programmer made in a definition: repeated ids or symbols, or a
// reference to an object, stat or parameter that does not exist. An empty
// list means the definition is consistent.
std::vector<std::string> validate(const GameDefinition& game);

// Generator parameter values from every bound parameter in the definition.
std::vector<std::pair<std::string, int>> generator_values(const GameDefinition& game);

// The value of a setting such as a check's "enabled" or "min".
int setting(const Check& check, const std::string& param_id, int fallback);

}  // namespace def
