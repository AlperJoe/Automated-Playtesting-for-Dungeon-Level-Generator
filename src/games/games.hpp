#pragma once
#include "core/definition/definition.hpp"
#include <vector>

// The games the tool offers. Each game is one definition, written by the
// programmer. Adding a game means adding its definition here; nothing else in
// the tool changes.

def::GameDefinition minidungeons();

std::vector<def::GameDefinition> all_games();
