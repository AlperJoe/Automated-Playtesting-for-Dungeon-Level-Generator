#pragma once
#include "core/definition/definition.hpp"

// A small definition for the BSP script (scripts/roguelike.lvs). It is not a
// game in the tool. Tests use it to run the code with a definition other than
// MiniDungeons, so the code cannot depend on one game without a test failing,
// and to keep the seed 42 reference map.
def::GameDefinition bsp_test_definition();
