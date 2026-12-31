# Agent portraits

The portraits of the reference players, drawn for this project in the style
of the Scout's portrait: flat shapes in ink, bone, blood and brass on a
sunburst. The tool mixes two or three of them by laying them over each other
(the player picked on the square), so all five stand in exactly the same
pose: the same coat, hood, face, raised hand, strap and sunburst. Only the
ground, what the head wears, the thing held up and the chest badge change:

| Player  | Ground  | Head           | Held up    | Badge        |
|---------|---------|----------------|------------|--------------|
| regular | grey    | bare hood      | a key      | one chevron  |
| coward  | light   | a cloth mask   | a potion   | a shield     |
| killer  | red     | a crested helm | a sword    | 3 chevrons   |
| runner  | light   | a scarf in the wind | a stopwatch | two arrows |
| hunter  | red     | a wide hat     | a gem      | a coin       |

The high end of a scale stands on red and the low end on a light ground.
Keep the shared parts in `make.py` (`figure`) the same when a portrait
changes, or the mixes stop lining up.

`make.py` writes one SVG per agent and `render.js` turns them into 600 by 720
PNGs.

```
cd art/portraits
python3 make.py
node render.js      # or: rsvg-convert -w 600 -h 720 agent-<id>.svg -o agent-<id>.png
```

Then copy `agent-<persona id>.png` into `unity/Assets/Playtester/Editor/Art`.
The tool finds a player's portrait by its persona id (`agent-regular`,
`agent-coward`, `agent-killer`, `agent-runner`, `agent-hunter`).
