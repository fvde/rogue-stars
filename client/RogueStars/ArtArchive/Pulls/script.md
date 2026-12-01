# Scene 05 — Pulls

One reusable animation for aliens, parts and blueprints. Fixed 9:16 camera.

1. Ready: inactive portal chamber and unpressed button.
2. Activation: swap to pressed glowing button; subtle screen shake.
3. Escalation: rotate and pulse portal sprites in order Grey → Green → Blue → Legendary Purple → Myth Red, stopping at highest pulled rarity. Increase scale, brightness and intensity at each stage.
4. Release: items pour out with energy burst, movement and scaling.
5. Rewards: transition to existing reward UI.

Suggested total durations: Grey 0.6s, Green 0.9s, Blue 1.2s, Legendary Purple 1.5s, Myth Red 1.8s.

For multi-pulls, escalate once to highest rarity then release all items. Skip setting bypasses animation. Reuse existing item sprites. Add outer glow, lightning, particles, shockwaves and environmental lighting in code.

Assets: chamber cropped slightly to exact 9:16 (936×1664); buttons from first stone-pedestal sheet, 620×480 shared canvases; portals from final approved sheet, 480×480 shared canvases. Native pixels and source alpha retained. Fine edge artifacts may remain from generation.
