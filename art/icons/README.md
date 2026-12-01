# Game pictures

Pictures of the things in a game, drawn for this project. Each game's object
names its picture in its `Look` (`Look.Icon`, for example `"monster"`), and
the Unity tool loads `unity/Assets/Playtester/Resources/GameIcons/<game id>/<icon>.png`.
A thing without a picture is drawn as its shape and colour.

The sources are the SVG files here. To make the PNGs (256 by 256, transparent):

```
cd art/icons/minidungeons
node ../render.js monster treasure potion entrance exit hero
```

then copy the PNGs into the game's Resources folder.
