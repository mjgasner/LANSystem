# LAN System skin kit

Everything an AI agent, or a person, needs to make a skin for the LAN System launcher.

## Make a skin with your own AI agent

1. Give your agent this whole folder (or the .zip). It works best with an agent that can run programs and look at pictures. One that can also make pictures will get the richest skins.
2. Paste this, with your own idea in it:

   > Read RULES.md in this skin kit and follow it. Make a complete LAN System skin in a new folder named `my-skin`.
   > The idea: **a flooded clockwork cathedral, brass and moss, with an octopus that has moved into the organ**.
   > On a scale of ridiculousness from 1 to 10, make it a 10. Show me a picture of the whole window before you cut it into parts. When the checker says OK, zip the folder.

3. In the launcher open **Settings**, and under **Skin** choose **Add a skin**. Pick the .zip.

If the launcher says something is wrong, copy its words to your agent. To try changes without zipping each time, choose **Open skins folder**, let the agent work in your skin's folder there, and press **Reload**.

## What is in here

| File | For |
|---|---|
| `RULES.md` | The rules and standards, the steps, and the whole file format |
| `skin.schema.json` | The format as a JSON Schema. Generated from the launcher's own code |
| `starter/` | Tidepool, a small complete skin, and `draw.py`, which draws all of it |
| `tools/skinart.py` | Python helpers: cut buttons from a picture, make their states, trace outlines, sculpt shapes |
| `examples/orbital.jpg` | Orbital, a skin made from a painted picture. This is how far to go |

The checker is the launcher itself, so what it says is what will happen:

```
LANCommander.Launcher.exe --check-skin C:\path\to\my-skin
```

In PowerShell, put ` | Out-Host` behind it to see the report there too. It opens no window and needs no server. It writes `check.txt` and pictures of the skin into `my-skin-check` beside the folder.

A skin can't run code, go online or reach files outside its folder, so it is safe to try one from a friend.
