cmake_minimum_required(VERSION 3.24)
project(playtester C CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# Single-config generators (Makefiles, Ninja) build optimized code by default.
if(NOT CMAKE_CONFIGURATION_TYPES AND NOT CMAKE_BUILD_TYPE)
    set(CMAKE_BUILD_TYPE RelWithDebInfo CACHE STRING "Build type" FORCE)
endif()

include(FetchContent)

# ── SDL3: window, input and the renderer ImGui draws with ─────────────────────
set(SDL_SHARED OFF CACHE BOOL "" FORCE)
set(SDL_STATIC ON  CACHE BOOL "" FORCE)
set(SDL_TEST_LIBRARY OFF CACHE BOOL "" FORCE)
FetchContent_Declare(
    sdl3
    GIT_REPOSITORY https://github.com/libsdl-org/SDL.git
    GIT_TAG        release-3.4.20
    GIT_SHALLOW    TRUE
)

# ── Dear ImGui: the tool's user interface ─────────────────────────────────────
FetchContent_Declare(
    imgui
    GIT_REPOSITORY https://github.com/ocornut/imgui.git
    GIT_TAG        v1.93.0
    GIT_SHALLOW    TRUE
)
FetchContent_MakeAvailable(sdl3 imgui)

add_library(imgui_lib STATIC
    ${imgui_SOURCE_DIR}/imgui.cpp
    ${imgui_SOURCE_DIR}/imgui_draw.cpp
    ${imgui_SOURCE_DIR}/imgui_tables.cpp
    ${imgui_SOURCE_DIR}/imgui_widgets.cpp
    ${imgui_SOURCE_DIR}/backends/imgui_impl_sdl3.cpp
    ${imgui_SOURCE_DIR}/backends/imgui_impl_sdlrenderer3.cpp
)
target_include_directories(imgui_lib PUBLIC
    ${imgui_SOURCE_DIR}
    ${imgui_SOURCE_DIR}/backends
)
target_link_libraries(imgui_lib PUBLIC SDL3::SDL3-static)

# ── LevelScript: Bojan's generator, from the submodule (pinned commit) ────────
add_subdirectory(external/levelscript/src)   # defines ls_lib

function(tool_warnings target)
    if(MSVC)
        target_compile_options(${target} PRIVATE /W4)
    else()
        target_compile_options(${target} PRIVATE -Wall -Wextra)
    endif()
endfunction()

# ── tool_core: everything except the UI ───────────────────────────────────────
# It does not link ImGui or SDL, so core code cannot use them. This keeps the
# core free of screen code, and only the UI has to be rewritten for Unity.
add_library(tool_core STATIC
    src/core/definition/definition.cpp
    src/core/level/level.cpp
    src/core/level/level_file.cpp
    src/core/level/generator_source.cpp
    src/core/checks/checks.cpp
    src/core/checks/generation_loop.cpp
    # The playtester before the tool work; removed when the new UI replaces it.
    src/core/checks/level_check.cpp
    src/core/level/level_source.cpp
    src/core/level/map.cpp
)
target_include_directories(tool_core PUBLIC src)
target_link_libraries(tool_core PUBLIC ls_lib)
tool_warnings(tool_core)

# ── tool_games: the game definitions the tool offers ──────────────────────────
# Everything specific to one game lives here (and in its generator script).
add_library(tool_games STATIC
    src/games/minidungeons.cpp
)
target_link_libraries(tool_games PUBLIC tool_core)
tool_warnings(tool_games)

# ── playtester: the UI ────────────────────────────────────────────────────────
add_executable(playtester
    src/ui/main.cpp
    src/ui/ui_style.cpp
    src/ui/map_view.cpp
)
target_link_libraries(playtester PRIVATE tool_games imgui_lib)
target_compile_definitions(playtester PRIVATE
    DEFAULT_SCRIPT="${CMAKE_SOURCE_DIR}/scripts/roguelike.lvs"
    SCRIPT_DIR="${CMAKE_SOURCE_DIR}/scripts"
    LEVEL_DIR="${CMAKE_SOURCE_DIR}/levels"
    ASSET_DIR="${CMAKE_SOURCE_DIR}/assets")
tool_warnings(playtester)

# ── tool_tests: tests for tool_core, without a window ─────────────────────────
add_executable(tool_tests
    tests/tool_tests.cpp
    tests/test_games.cpp
)
target_link_libraries(tool_tests PRIVATE tool_games)
target_compile_definitions(tool_tests PRIVATE
    SCRIPT_DIR="${CMAKE_SOURCE_DIR}/scripts"
    GOLDEN_DIR="${CMAKE_SOURCE_DIR}/tests/golden"
    LEVEL_DIR="${CMAKE_SOURCE_DIR}/levels")
tool_warnings(tool_tests)

enable_testing()
add_test(NAME tool_tests COMMAND tool_tests)
