---
name: spine-agent
description: See, measure, edit and check Spine 4.2 skeletons (.json, .skel + .atlas) from a shell or over MCP, without the editor GUI. Use when an agent has to look at a rig or a clip (PNG strips with bone names and a coordinate grid), read poses and motion as numbers, author or change animation (keys, eases, layers, timing, world-space reach / aim / place, draw order, drawings, new bones and slots), check a clip for mechanical trouble, compare two rigs, or convert between .skel, .json and .spine.
---

# spine-agent

A command-line tool (and MCP server) that gives an agent what the Spine editor gives a person: eyes, a ruler, hands and a second opinion. It runs the official Spine 4.2 runtime, so poses, constraints and physics are what a game shows. Only format conversion needs the Spine editor.

```
node <this folder>/cli.mjs <command> <rig> [options]        (first time: npm ci in this folder; Node 18+)
node <this folder>/cli.mjs help [command]
```

`<rig>` is a `.json`, a `.skel`, or an `.atlas`. Pictures are found on their own: the `.atlas` next to the rig, else the rig's images folder, else flat boxes. Every command prints text; add `--json` for data.

Units everywhere: seconds; world units with **y up**; degrees, **counter-clockwise**. Key values are **relative to the setup pose** exactly as in Spine (rotate / x / y: 0 means "as in setup"; scale: 1).

## The loop

1. **Know the rig.** `info rig` (animations, counts), `info rig --bones` (tree), `info rig --slots` (draw order and the alternative drawings of each slot), `info rig --constraints`, `info rig --find hand`, `parts rig -o parts.png` (a picture of every drawing with its slot, attachment and bone name).
2. **Look.** `render` writes a PNG in about 0.1 s. Read it. Use `--labels` to learn which bone is which and `--grid` to read coordinates off the picture.
3. **Measure.** `pose` for one moment, `sample` for how something moves through a clip. Before authoring, sample the rig's own clips to borrow their scale of motion.
4. **Edit.** `edit rig.json ops.json -o new.json --look strip.png` applies a list of operations and draws the result.
5. **Verify.** Look at the strip. Then `check new.json --anim NAME --baseline rig.json` (only the trouble the edit brought in) and `diff rig.json new.json` (only what was meant to change changed).
6. **Deliver.** `editor convert new.json out.skel` for a game, `editor convert new.json out.spine` for a person to open in Spine, `video` for a person to watch.

Never call a motion done from numbers. `check` finds mechanical trouble; whether it looks right needs a picture.

## Looking

```
render rig --anim attack --frames 8 -o strip.png                 a strip of the whole clip, one camera
render rig --anim attack --time 0.3 --labels "arm_*,hand_r" --grid   one pose with bone names and world coordinates
render rig --anim hurt --times 0,0.1,0.25,0.5 --onion --trail head   ghosts of four moments and the path of a bone
render rig --anim idle_loop --time 1 --highlight r_hand --outline r_hand   one slot, its triangles drawn
render rig --anim idle_loop --layer hurt@1.0 --from 0.8 --to 2 --fps 10    a clip on a higher track, starting at 1.0 s
render rig --anim idle_loop --time 1 --set "arm_upper_r.rotation+=30"      "what if": try a change without editing
video  rig --anim attack -o attack.mp4                               for a person (needs ffmpeg)
```

The result names the view: `x0..x1, y0..y1 at N px per unit`, so `world x = x0 + px / N`, `world y = y1 - py / N` inside a frame. `--view x0,y0,x1,y1` fixes the camera; `--size` sets the pixels. Physics constraints are simulated from time 0 in 1/60 s steps (`--physics none` switches them off). A moment asked for is taken a hair late on purpose, so that a key exactly at that time has taken effect.

## Measuring

```
pose rig --anim idle_loop --time 0.5 --bones "arm_*,hand_*" --ik --slots
sample rig --anim attack --bones hand_r,cog --fields wx,wy,wrot            range, extremes, peak speed (add --table for CSV)
info rig --anim attack --bones arm_upper_r                                 every key of a bone, with curve types
```

`pose` gives, per bone: world position, world direction, tip; **local** values (what keys say) and **applied** values (after IK, transform constraints, physics). `--ik` shows `reach`: above 1 the target is farther than the limb is long.

## Editing

`edit` works on JSON (`editor convert x.skel x.json` first if needed). Operations are JSON objects, applied in order; every name is checked (with "did you mean"), and if one operation fails nothing is written. The source is never overwritten unless `--in-place`; `--dry` only checks.

`node cli.mjs help edit` lists every operation and its fields. The ones that matter most:

```json
[
  {"op": "new_anim", "name": "bow"},
  {"op": "copy_pose", "anim": "bow", "time": 0,   "from_anim": "idle_loop", "from_time": 0},
  {"op": "copy_pose", "anim": "bow", "time": 1.7, "from_anim": "idle_loop", "from_time": 0},
  {"op": "pose", "anim": "bow", "time": 0.65, "add": true,
   "bones": {"body_lower": {"rotate": -16}, "body_upper": {"rotate": -12}, "head": {"rotate": -14}}},
  {"op": "keys", "anim": "bow", "bone": "head", "rotate": [[1.1, -12], [1.4, 4, "overshoot"]], "add": true},
  {"op": "place", "anim": "bow", "bone": "cog", "times": [0.65, 1.1], "to": {"bone": "cog", "offset": [-25, -38]}},
  {"op": "reach", "anim": "bow", "chain": ["arm_upper_l", "arm_lower_l"], "end": "hand_l",
   "times": [0.7, 1.15], "to": {"bone": "body_upper", "point": "tip", "offset": [40, -30]}},
  {"op": "stagger", "anim": "bow", "bones": ["body_mid", "body_upper", "head"], "by": 0.04, "channels": ["rotate"]},
  {"op": "attachment", "anim": "bow", "slot": "l_hand_a", "keys": [[0.5, "l_hand_b"], [1.3, "l_hand_a"]]},
  {"op": "draw_order", "anim": "bow", "time": 0.6, "move": ["l_hand_a"], "above": "hood", "until": 1.2}
]
```

Which operation for which wish:

| Wish | Operation |
| --- | --- |
| A new clip that starts and ends in the idle pose | `new_anim`, then `copy_pose` from the idle at the first and last time |
| A new clip that is a variant of an existing one | `new_anim` with `copy`, then change it |
| Set values at times (pose to pose) | `keys` (one bone, lists of `[time, value, ease]`) or `pose` (many bones, one time) |
| A change on top of motion that is already there | `offset` (an envelope that starts and ends at 0); or `keys` / `pose` with `"add": true` |
| Put a hand, foot or tip at a world point | `reach` for bones posed by rotation (FK); `place` on the IK target when the limb is IK (`info --constraints` tells) |
| Point something at something | `aim` with `to`, or `aim` with `angle` for a world direction |
| Move the whole body, a prop, an IK target | `place` |
| Bigger or smaller motion | `amplify` |
| Faster, slower, longer hold | `retime` |
| Follow-through: outer bones later than inner ones | `stagger` (wraps round loops; on one-shot clips the ends stay) |
| A loop that closes | `loop_close`, then `check` |
| Motion computed by code (a formula, a simulation) | `bake`: dense samples in, few bezier keys out |
| Borrow motion from another clip | `copy_keys` (a stretch) or `copy_pose` (one moment) |
| Swap a drawing, fade, bring in front | `attachment`, `alpha`, `draw_order` |
| A new part | `add_bone`, `add_slot`, `add_attachment` (with `image`), then keys as usual |

Eases shape the stretch that **arrives** at a key: `linear`, `ease`, `easeIn`, `easeOut`, `snap` (there almost at once, then settles), `overshoot`, `anticipate`, `stepped`, or `[x1, y1, x2, y2]` as fractions like CSS cubic-bezier. With none given, straight stretches next to a new key become `ease` and curves that already exist are kept.

## Things that go wrong, and what the tool says

- **Before its first key a property sits in the setup pose**, then jumps to the first key. A new clip whose bones are not keyed at time 0 starts in the setup pose, which is rarely the idle pose. Key the start (`copy_pose` from the idle). `check` reports this as `late first key`.
- **Older keys between your keys still act.** `reach` / `aim` / `place` given several `times` remove older keys between them. `keys` does not unless `"replace": "range"`. `delete_keys` clears a span.
- **Rotation has no unique number.** 170 and -190 are the same pose and a different motion. Solved rotations are written with the turn nearest to the keys around them; `check` reports `long turn` when two neighbouring keys are more than 180 apart. Fix by adding or subtracting 360 in a `keys` operation.
- **Out of reach.** `reach` reports the miss in units and says `OUT OF REACH` when the limb is straight and still short. Move the body (`place` on the hip bone), or pick a nearer target. For IK limbs `check` reports `out of reach` with the times.
- **An IK-driven bone cannot be turned.** `reach` refuses and names the IK target to `place` instead.
- **Two-bone limbs bend one of two ways.** `"bend": "+"` (counter-clockwise at the middle joint) or `"-"`. Without it the limb keeps the way it bends now.
- **A drawing that does not exist** shows nothing in a game without any error. `edit` refuses it; `check` reports `missing drawing`.
- **Physics** (cloth, hair) depends on what happened before. Pictures simulate from time 0; world-space goals are solved with physics off. Do not key physics-driven bones; let them follow.

## Checking and comparing

```
check rig                                   every clip: loop seams, IK out of reach, missing drawings, long turns, pops, stiffness
check new.json --anim bow --baseline rig.json     only what the edit brought in
diff rig.json new.json                      added / removed things; per shared clip the bones that changed themselves, when and by how much
```

`diff` separates bones whose own values changed from bones that merely follow them, and ignores differences the size of format rounding (JSON keeps two decimals; `--tolerance 0` shows all).

## Formats (the only part that needs the Spine editor)

```
editor convert rig.skel rig.json        binary to editable JSON (two launches, about 20 s)
editor convert new.json new.skel        JSON to binary for a game
editor convert new.json new.spine       a project a person can open
editor unpack rig.atlas images/         loose PNGs from an atlas
editor pack images/ out/ --name rig --scale 0.5
```

The editor runs without a window, pinned to the Spine version the data was saved with. Set `SPINE_EDITOR` if it is not installed in its default place.

## As an MCP server

`node <this folder>/mcp.mjs` speaks MCP over stdio. Tools `spine_info`, `spine_pose`, `spine_sample`, `spine_render`, `spine_video`, `spine_parts`, `spine_edit`, `spine_check`, `spine_diff`, `spine_editor` take the same options as the commands (paths absolute); pictures come back inline.

## Limits

- Spine 4.2 data only.
- `edit` does not touch meshes (vertices, weights, deform keys), path-constraint keys, colour keys other than alpha, or skins beyond adding region drawings; it adds bones, slots and constraints but does not delete or rename them. Do those in the Spine editor.
- The renderer is a software rasteriser: region and mesh drawings, tint and dark tint, clipping, sequences and blend modes are drawn; the multiply blend is approximate on a transparent background.
- `check` knows nothing about appeal, weight or timing taste.
