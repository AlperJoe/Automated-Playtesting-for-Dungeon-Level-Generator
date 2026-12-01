/* LevelScript bridge: a plain C interface to LevelScript, built as a shared
 * library (ls_bridge.dll on Windows, libls_bridge.so on Linux,
 * libls_bridge.dylib on macOS).
 *
 * Unity (C#) cannot call C++ classes, only plain C functions in a library.
 * This file is that interface and nothing more: it knows LevelScript, but it
 * knows nothing about games, objects or the tool. The C# side maps tags to
 * objects, exactly like GeneratorSource does in C++.
 *
 * Rules that hold for every function:
 *  - Nothing throws and nothing crashes on bad input. A NULL handle or an
 *    unknown name reads as empty (0, -1 or "").
 *  - Strings returned by the bridge belong to the handle. They stay valid
 *    until the next call on the same handle, or until lsb_free.
 *  - One handle is used from one thread at a time.
 */
#ifndef LS_BRIDGE_H
#define LS_BRIDGE_H

#include <stdint.h>

#if defined(_WIN32)
#  if defined(LS_BRIDGE_BUILD)
#    define LSB_API __declspec(dllexport)
#  else
#    define LSB_API __declspec(dllimport)
#  endif
#else
#  define LSB_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* Changes when a function below changes, so the C# side can refuse an old
 * library instead of crashing. */
#define LSB_VERSION 1

typedef struct lsb_generator lsb_generator;

LSB_API int lsb_version(void);

/* Reads and compiles a script file. Never returns NULL: on failure the handle
 * holds the error, lsb_error is not empty and the handle cannot generate.
 * A `use` inside the script is read relative to the script's folder.
 * To reload a script, load it again into a new handle and free the old one
 * only if the new one has no error, so a typo never loses a working version. */
LSB_API lsb_generator* lsb_load(const char* script_path);
LSB_API void lsb_free(lsb_generator* g);

LSB_API const char* lsb_error(const lsb_generator* g);     /* "" when the script compiled */
LSB_API const char* lsb_warnings(const lsb_generator* g);  /* compile warnings, then those of the last run; lines end with \n */

/* The params the script declares and that can be set from outside
 * (derived params are left out), in the order the script declares them. */
LSB_API int lsb_param_count(const lsb_generator* g);
LSB_API const char* lsb_param_name(const lsb_generator* g, int index);

/* The value mask of a tag, by its qualified name ("level.wall"); 0 when the
 * script has no such tag. A mask can have several bits ("level.solid"). */
LSB_API int lsb_tag(const lsb_generator* g, const char* qualified_name);

/* Runs the script's "main" sequence (or its first sequence) with a seed and
 * param values. names[i] gets values[i]; names the script does not declare
 * are ignored. Returns 1 on success, 0 when the handle cannot generate.
 * The result stays in the handle until the next lsb_generate. */
LSB_API int lsb_generate(lsb_generator* g, uint64_t seed,
                         const char* const* names, const int* values, int count);

/* Size of the last generated level (0 before the first lsb_generate). */
LSB_API int lsb_width(const lsb_generator* g);
LSB_API int lsb_height(const lsb_generator* g);

/* Copies one grid layer of the last level, row by row (index = y * width + x),
 * into out. A tag layer gives each cell's value mask (0 for an empty cell);
 * a number layer gives the numbers. Writes at most out_len cells and returns
 * how many it wrote, or -1 when there is no layer with this name. */
LSB_API int lsb_read_grid(const lsb_generator* g, const char* layer, int* out, int out_len);

#ifdef __cplusplus
}
#endif

#endif
