// A name for a level, made from its seed: "The Drowned Vault" for one seed,
// always the same name for the same seed. The designer reads a name more
// easily than a number, and the number stays beside it to get the level back.
//
// The words are the tool's own and fit any dungeon-like game; nothing here is
// specific to one game.

namespace Playtester.Core
{
    public static class LevelNames
    {
        static readonly string[] Adjectives =
        {
            "Drowned", "Hollow", "Sunken", "Ashen", "Forgotten", "Silent", "Crooked", "Burning",
            "Frozen", "Broken", "Hidden", "Iron", "Bitter", "Pale", "Shattered", "Restless",
            "Black", "Crimson", "Weeping", "Buried", "Cold", "Gilded", "Rotten", "Narrow",
            "Endless", "Bleeding", "Lost", "Howling", "Rusted", "Sleeping", "Twisted", "Last",
        };

        static readonly string[] Places =
        {
            "Vault", "Crypt", "Cellar", "Halls", "Catacomb", "Pit", "Warren", "Keep",
            "Tunnels", "Barracks", "Chapel", "Mines", "Sewers", "Labyrinth", "Ossuary", "Dungeon",
            "Cistern", "Forge", "Tomb", "Den", "Galleries", "Prison", "Hold", "Archive",
            "Grotto", "Bastion", "Undercroft", "Trench", "Sanctum", "Quarry", "Gate", "Cells",
        };

        // "The Drowned Vault".
        public static string For(ulong seed)
        {
            var rng = new Rng(unchecked(seed * 0x9E3779B97F4A7C15UL + 0x5851F42D4C957F2DUL));
            string adjective = Adjectives[rng.Range(0, Adjectives.Length - 1)];
            string place = Places[rng.Range(0, Places.Length - 1)];
            return "The " + adjective + " " + place;
        }
    }
}
