# MiniDungeons levels

These 11 levels are copied unchanged from the MiniDungeons 1 repository by Sentient Designs:
https://github.com/sentientdesigns/minidungeons (folder `dungeons`, commit `298b86c`, 2017-06-07).

The repository's README says these are the levels used in the MiniDungeons research: `map0` is the tutorial, and `map1` to `map10` are the 10 levels used for human playtests and agents. This has not been checked against Figure 1 of Liapis et al. (2015).

## License and citation

The repository is released under the GNU Lesser General Public License (LGPL). Its README asks research projects to cite:

> Christoffer Holmgård, Antonios Liapis, Julian Togelius, Georgios N. Yannakakis. Generative Agents for Player Decision Modeling in Games. Poster Proceedings of the 9th Conference on the Foundations of Digital Games, 2014.

## Format

Each file is a 12×12 grid of characters, one row per line. The meanings below come from the repository's loader code (`src/dungeon/DungeonLoader.java`):

| Character | Meaning |
|---|---|
| `.` | Empty floor |
| `#` | Wall |
| `E` | Entrance (the hero starts here) |
| `X` | Exit |
| `r` | Treasure |
| `p` | Potion |
| `m` | Monster |

The repository's README gives a different table (`r` for the exit and `t` for treasure). The loader code above is what the game actually uses.

Every level has one entrance, one exit, 4 potions, 7 treasures and 8 monsters, except `map9`, which has 7 monsters.

## Rules in the code

From `src/dungeon/play/PlayMap.java` and `Monster.java`:

- The hero starts with 40 HP.
- A monster deals a random 5 to 14 damage (base 10, range 10). The README says 6 to 15, but the code gives 5 to 14, which matches Liapis et al. (2015).
- A potion heals 10 HP.
- A treasure adds 1 to the treasure count.
