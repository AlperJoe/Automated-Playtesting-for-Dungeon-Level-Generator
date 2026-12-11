# Agent portraits

The portraits of the agents on the Vanguard tab, drawn for this project in
the style of the Scout's portrait: flat shapes in ink, bone, blood and brass
on a sunburst. The high end of a scale stands on red, and the low end on a
light ground (the runner here, and the coward, whose portrait was made
separately). The runner's stopwatch and the dial behind her have almost run
down, because she plays as if time is running out.

`make.py` writes one SVG per agent and `render.js` turns them into 600 by 720
PNGs.

```
cd art/portraits
python3 make.py
node render.js
```

Then copy `agent-<persona id>.png` into `unity/Assets/Playtester/Editor/Art`.
The tool finds an agent's portrait by its persona id (`agent-runner`,
`agent-killer`, `agent-hunter`).
