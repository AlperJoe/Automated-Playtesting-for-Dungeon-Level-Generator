#!/bin/sh
# Builds the LevelScript bridge on macOS or Linux and copies it into the Unity project.
#   ./build.sh
# Needs CMake and a C++ compiler. On macOS: xcode-select --install, then brew install cmake.
# Run it with Unity closed, or restart Unity afterwards, so Unity loads the new library.
set -e
cd "$(dirname "$0")"

# LevelScript is a git submodule. A plain clone leaves its folder empty.
if [ ! -f external/levelscript/src/CMakeLists.txt ]; then
    git submodule update --init --recursive
fi

if [ "$(uname)" = "Darwin" ]; then
    # One file for both Apple silicon and Intel Macs.
    cmake -S . -B build-bridge -DBRIDGE_ONLY=ON -DCMAKE_BUILD_TYPE=Release \
        "-DCMAKE_OSX_ARCHITECTURES=arm64;x86_64"
    LIB=libls_bridge.dylib
    DEST=unity/Assets/Plugins/macOS
else
    cmake -S . -B build-bridge -DBRIDGE_ONLY=ON -DCMAKE_BUILD_TYPE=Release
    LIB=libls_bridge.so
    DEST=unity/Assets/Plugins/Linux/x86_64
fi

cmake --build build-bridge --target ls_bridge --parallel
mkdir -p "$DEST"
cp "build-bridge/$LIB" "$DEST/"
echo "Copied $LIB into $DEST. Open the project in Unity and choose Tools > Vanguard."
