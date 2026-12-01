#include "core/definition/definition.hpp"

#include <set>
#include <utility>

namespace def {

const char* category_name(Category c) {
    switch (c) {
    case Category::Environment:   return "Environment";
    case Category::MainCharacter: return "Main Character";
    case Category::Threat:        return "Threat";
    case Category::Supplement:    return "Supplement/Items";
    case Category::Goal:          return "Goal";
    }
    return "?";
}

// ── Parameter builders ────────────────────────────────────────────────────────

Param number(std::string id, std::string label, int value, int min, int max, std::string help) {
    Param p;
    p.id = std::move(id);
    p.label = std::move(label);
    p.help = std::move(help);
    p.type = ParamType::Number;
    p.value = value;
    p.min = min;
    p.max = max;
    return p;
}

Param amount_fixed(std::string id, std::string label, int value, int min, int max,
                   std::string help) {
    Param p = number(std::move(id), std::move(label), value, min, max, std::move(help));
    p.type = ParamType::Amount;
    p.random = false;
    p.lo = value;
    p.hi = value;
    return p;
}

Param amount_range(std::string id, std::string label, int lo, int hi, int min, int max,
                   std::string help) {
    Param p = number(std::move(id), std::move(label), (lo + hi) / 2, min, max, std::move(help));
    p.type = ParamType::Amount;
    p.random = true;
    p.lo = lo;
    p.hi = hi;
    return p;
}

Param toggle(std::string id, std::string label, bool on, std::string help) {
    Param p = number(std::move(id), std::move(label), on ? 1 : 0, 0, 1, std::move(help));
    p.type = ParamType::Toggle;
    return p;
}

Param choice(std::string id, std::string label, std::vector<std::string> options, int index,
             std::string help) {
    Param p = number(std::move(id), std::move(label), index, 0,
                     options.empty() ? 0 : (int)options.size() - 1, std::move(help));
    p.type = ParamType::Choice;
    p.options = std::move(options);
    return p;
}

Param fixed(Param p)  { p.editable = false; return p; }
Param hidden(Param p) { p.visible = false; p.editable = false; return p; }
Param bound(Param p, std::string generator_param) {
    p.generator_param = std::move(generator_param);
    return p;
}

Effect change_stat(std::string stat, std::string param, int sign) {
    Effect e;
    e.kind = EffectKind::ChangeStat;
    e.stat = std::move(stat);
    e.param = std::move(param);
    e.sign = sign;
    return e;
}

Effect remove_self() {
    Effect e;
    e.kind = EffectKind::Remove;
    return e;
}

// ── Lookups ───────────────────────────────────────────────────────────────────

int GameDefinition::object_index(const std::string& oid) const {
    for (int i = 0; i < (int)objects.size(); ++i)
        if (objects[i].id == oid) return i;
    return -1;
}

int GameDefinition::object_by_symbol(char symbol) const {
    if (symbol == 0) return -1;
    for (int i = 0; i < (int)objects.size(); ++i)
        if (objects[i].symbol == symbol && objects[i].layer != Layer::None) return i;
    return -1;
}

const Object* GameDefinition::object(const std::string& oid) const {
    const int i = object_index(oid);
    return i < 0 ? nullptr : &objects[i];
}

Object* GameDefinition::object(const std::string& oid) {
    const int i = object_index(oid);
    return i < 0 ? nullptr : &objects[i];
}

int GameDefinition::stat_index(const std::string& sid) const {
    for (int i = 0; i < (int)stats.size(); ++i)
        if (stats[i].id == sid) return i;
    return -1;
}

int GameDefinition::default_ground() const {
    for (int i = 0; i < (int)objects.size(); ++i)
        if (objects[i].default_ground) return i;
    return -1;
}

int GameDefinition::hero_start_object() const {
    for (int i = 0; i < (int)objects.size(); ++i)
        if (objects[i].hero_start) return i;
    return -1;
}

const Param* GameDefinition::find_param(const std::string& object_id,
                                        const std::string& param_id) const {
    const Object* o = object(object_id);
    if (!o) return nullptr;
    for (const auto& p : o->properties)
        if (p.id == param_id) return &p;
    for (const auto& p : o->placement)
        if (p.id == param_id) return &p;
    return nullptr;
}

Param* GameDefinition::check_setting(const std::string& check_id, const std::string& param_id) {
    for (auto& c : goal.checks)
        if (c.id == check_id)
            for (auto& p : c.settings)
                if (p.id == param_id) return &p;
    return nullptr;
}

const Param* GameDefinition::check_setting(const std::string& check_id,
                                           const std::string& param_id) const {
    return const_cast<GameDefinition*>(this)->check_setting(check_id, param_id);
}

int setting(const Check& check, const std::string& param_id, int fallback) {
    for (const auto& p : check.settings)
        if (p.id == param_id) return p.value;
    return fallback;
}

// ── Validation ────────────────────────────────────────────────────────────────

std::vector<std::string> validate(const GameDefinition& game) {
    std::vector<std::string> problems;
    auto problem = [&](const std::string& s) { problems.push_back(game.id + ": " + s); };

    std::set<std::string> ids;
    std::set<char> symbols;
    for (const auto& o : game.objects) {
        if (o.id.empty()) problem("an object has no id");
        if (!ids.insert(o.id).second) problem("object id '" + o.id + "' is used twice");
        if (o.symbol != 0) {
            if (o.layer == Layer::None)
                problem("object '" + o.id + "' has a symbol but is not on the map");
            if (!symbols.insert(o.symbol).second)
                problem(std::string("symbol '") + o.symbol + "' is used twice");
        }
        std::set<std::string> pids;
        for (const auto* list : {&o.properties, &o.placement})
            for (const auto& p : *list)
                if (!pids.insert(p.id).second)
                    problem("object '" + o.id + "' has parameter '" + p.id + "' twice");
        for (const auto& b : o.behaviors)
            for (const auto& e : b.effects) {
                if (e.kind != EffectKind::ChangeStat) continue;
                if (game.stat_index(e.stat) < 0)
                    problem("object '" + o.id + "' changes unknown stat '" + e.stat + "'");
                bool found = false;
                for (const auto& p : o.properties) found |= p.id == e.param;
                if (!found)
                    problem("object '" + o.id + "' reads unknown property '" + e.param + "'");
            }
    }

    std::set<std::string> sids;
    for (const auto& s : game.stats) {
        if (!sids.insert(s.id).second) problem("stat '" + s.id + "' is used twice");
        if (!s.start_param.empty() && !game.find_param(s.start_object, s.start_param))
            problem("stat '" + s.id + "' starts from unknown parameter '" + s.start_object +
                    "." + s.start_param + "'");
        if (!s.max_stat.empty() && game.stat_index(s.max_stat) < 0)
            problem("stat '" + s.id + "' has unknown upper limit '" + s.max_stat + "'");
    }

    auto check_condition = [&](const Condition& c) {
        if (c.kind == ConditionKind::OnObject && game.object_index(c.object) < 0)
            problem("a condition refers to unknown object '" + c.object + "'");
        if (c.kind != ConditionKind::OnObject && game.stat_index(c.stat) < 0)
            problem("a condition refers to unknown stat '" + c.stat + "'");
    };
    for (const auto& c : game.goal.win) check_condition(c);
    for (const auto& c : game.goal.lose) check_condition(c);
    if (game.goal.win.empty()) problem("the goal has no win condition");

    std::set<std::string> cids;
    for (const auto& c : game.goal.checks)
        if (!cids.insert(c.id).second) problem("check '" + c.id + "' is used twice");

    if (game.hero_start_object() < 0) problem("no object marks where the hero starts");
    if (!game.level_files.empty() && game.default_ground() < 0)
        problem("level files need a default ground object");
    return problems;
}

std::vector<std::pair<std::string, int>> generator_values(const GameDefinition& game) {
    std::vector<std::pair<std::string, int>> values;
    auto add = [&](const Param& p) {
        if (p.generator_param.empty()) return;
        if (p.type == ParamType::Amount) {
            values.emplace_back(p.generator_param + "_min", p.random ? p.lo : p.value);
            values.emplace_back(p.generator_param + "_max", p.random ? p.hi : p.value);
        } else {
            values.emplace_back(p.generator_param, p.value);
        }
    };
    for (const auto& o : game.objects) {
        for (const auto& p : o.properties) add(p);
        for (const auto& p : o.placement) add(p);
    }
    return values;
}

}  // namespace def
