// The edit operations in short. Shown by "spine-agent help edit" and in the MCP tool description; GUIDE.md has examples.
export const OPS_HELP = `Operations are JSON objects {"op": NAME, ...}, applied in order; if one fails nothing is written.
Times in seconds. Values are relative to the setup pose (rotate, x, y: 0 = setup; scaleX, scaleY: 1 = setup), as in Spine.
A key is [time, value] or [time, value, ease]; the ease shapes the stretch that ARRIVES at that key:
linear, ease, easeIn, easeOut, snap, overshoot, anticipate, stepped, or [x1, y1, x2, y2] as fractions.
With no ease given, straight stretches next to a new key become "ease" and curves that already exist are kept.
Bone channels: rotate, x, y, scaleX, scaleY, shearX, shearY.

Animations
  new_anim     {name, copy?: existing, replace?}          delete_anim {anim}          rename_anim {anim, to}
Keys on bones
  keys         {anim, bone, rotate?: [keys], x?: ..., add?: true (values are added to what is there),
                replace?: "range" (drop older keys between the first and last new key) | "all"}
  pose         {anim, time, bones: {bone: {rotate: v, x: v, ...}}, ease?, add?}      many bones at one moment
  offset       {anim, bone, rotate?: [[t, 0], [t, amount], ..., [t, 0]], ...}         a layer on top; older keys inside move with it
  amplify      {anim, bones, factor, channels?, about?: "first"|"mean"|"setup"|number, from?, to?}    bigger / smaller motion
  bake         {anim, bone, channel, samples: [[t, v], ...], tolerance?}              dense samples -> few bezier keys
  delete_keys  {anim, bones?, slots?, channels?, from?, to?}
  copy_pose    {anim, time, from_anim, from_time?, bones?, ease?}                     a pose of another clip as keys here
  copy_keys    {anim, from_anim, bones, from?, to?, at?}                              a stretch of another clip's keys
Timing
  retime       {anim, from?, to?, scale? | duration?}     faster / slower span; everything after it moves along
  stagger      {anim, bones: [in order], by: seconds, channels?, wrap?, each?: false} delay each bone more than the last (follow-through); wraps round loops
  loop_close   {anim, duration?}                          the end equals the start
World-space goals (solved on the runtime, written as keys; several "times" keep the limb bending the same way and own the stretch between them)
  reach        {anim, time | times, chain: [parent, ..., child], end?: bone, point?: "origin"|"tip", to: [x, y] | {bone, point?, offset?}, bend?: "+"|"-", ease?}
  aim          {anim, time | times, bone, to: [x, y] | {bone...} | angle: degrees}
  place        {anim, time | times, bone, to: [x, y] | {bone...}}                     moves the bone itself: IK targets, roots, props
Slots, events, constraints
  attachment   {anim, slot, keys: [[t, "drawing" | null], ...]}
  alpha        {anim, slot, keys: [[t, 0..1, ease?], ...]}
  draw_order   {anim, time, move: [slots], above: slot | behind: slot, until?: time}
  event        {anim, time, name, int?, float?, string?, create?: true}
  ik           {anim, constraint, keys: [[t, {mix?, bendPositive?, softness?, stretch?, compress?}], ...]}
  physics_reset {anim, times: [...], constraint?}
The rig itself (setup pose)
  set_bone     {bone, x?, y?, rotation?, length?, scaleX?, scaleY?}
  add_bone     {name, parent, at?: [world x, y] | x?, y?, rotation?, length?}
  add_slot     {name, bone, above?: slot | behind?: slot, attachment?, blend?}
  add_attachment {slot, name, image?: png (copied into the images folder; gives the size) | width, height, x?, y?, rotation?, scaleX?, scaleY?, show?: true}
  set_slot     {slot, attachment?, color?, blend?}
  add_ik       {name, bones: [one or two], target, bendPositive?, mix?}
  add_physics  {name, bone, rotate?: 0..1, x?, y?, inertia?, strength?, damping?, mass?, gravity?, wind?, mix?}
  add_event    {name}`;
