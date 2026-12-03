# Buffs on the worm

Owner 2026-12-03: "Buffs need to have an icon (if in doubt from the source skill) and need to be always visible on the worm."

## How they show

- Every buff on the worm gets an icon in a row under its status icons, on a green disc, for exactly as long as it lasts:
  from its `Buff` log entry until its `BuffExpired` entry (BattleSimulator: `RemoveBuff` logs it; primed one-shots log it
  when used, `PrimedBuff` in its Stacks).
- Icon: the source skill's own icon, else what carries the skill (part icon, alien portrait, hero skin; `SkillArt.Of`).
- One icon per source skill and stat with its number of stacks (owner 2026-12-03: how long each stack lasts is tracked
  per stack, not shown): "2" for two Quicksilver stacks, a primed next hit "1", sure crits "2". A tap shows the source
  skill (SkillTooltip).
- Kit counters of the worm and its mount (the mount's charge or coil, a hero's counter or timer) show as buffs on the
  worm too, with their value, while above 0.
- The HUD's ATK / DEF read the same list (exact end, no more estimated durations).

Not on the row (they have their own display): Guard / Block (guard chip), shields (the bar), statuses (debuffs, the row above). One-offs logged as a Buff without a lasting effect
(extra turns, in-battle coins, rider attacks) show only their popup. Mounts give no stat buffs (their kits work through
counters and volleys).

## Every buff source (generated from content, 2026-12-03)

Primed one-shots come from parts: Empower (next hit / next rage attack / next defence ignore) and SureCrit.

| Source | Carrier | Skill | Buff | Icon |
|---|---|---|---|---|
| Run skill | — | Rally Cry (`alien_rally_cry`) | Atk 6%  next_turn on the worm | own skill icon |
| Run skill | — | Opening Flurry (`combo_opening`) | ComboChance 30 1r  on the worm | own skill icon |
| Run skill | — | Battle Rhythm (`combo_rhythm`) | Atk 2.5%  reset_no_combo on the worm | own skill icon |
| Run skill | — | Brace (`counter_brace`) | DamageReduction 12  until_turn on the worm | own skill icon |
| Run skill | — | Heat Siphon (`fire_heat_siphon`) | consume-buff buff:Atk:$;cap:60 | own skill icon |
| Lab skill | — | Shatter (`lab_shatter`) | Atk 10%  stack:15 on the worm; Atk 10%  stack:15 on the worm | own skill icon |
| Run skill | — | Stasis Field (`time_stasis`) | EchoDamage 25 1r  on the worm | own skill icon |
| Hero | hero_beast_tamer | Pack Spirit (`hero_beast_tamer_trait`) | Atk 1%  stack:15 on the worm; Atk 1%  stack:15 on the worm | hero skin |
| Hero | hero_noodle_ninja | Noodle Knot (`hero_noodle_ninja_ability`) | ComboChance 30  until_turn on the worm; CounterChance 30  until_turn on the worm | hero skin |
| Hero | hero_noodle_ninja | Noodle Knot (`hero_noodle_ninja_ability_3`) | ComboChance 40  until_turn on the worm; CounterChance 40  until_turn on the worm | hero skin |
| Part | e_arm_strike | Plasma Strike Cannon (`e_arm_strike_sk1`) | primed next hit +50% | part icon |
| Part | e_arm_swift | Plasma Swift Whip (`e_arm_swift_sk1`) | Speed 3%  stack:10 on the worm | part icon |
| Part | e_body_keen | Plasma Keen Shell (`e_body_keen_sk1`) | CritChance 15  next_attack on the worm | part icon |
| Part | e_body_strike | Plasma Strike Shell (`e_body_strike_sk1`) | Atk 4%  stack:5 on the worm | part icon |
| Part | e_body_swift | Plasma Swift Shell (`e_body_swift_sk1`) | Dodge 30  until_turn on the worm | part icon |
| Part | e_head_strike | Plasma Strike Helm (`e_head_strike_sk1`) | primed next hit +100% | part icon |
| Part | e_head_swift | Plasma Swift Helm (`e_head_swift_sk1`) | Speed 20% 2r  on the worm | part icon |
| Part | e_legs_keen | Plasma Keen Legs (`e_legs_keen_sk1`) | sure crit x1  | part icon |
| Part | e_legs_swift | Plasma Swift Legs (`e_legs_swift_sk1`) | Dodge 20 1r  on the worm | part icon |
| Part | e_tail_keen | Plasma Keen Tail (`e_tail_keen_sk1`) | sure crit x1 turn | part icon |
| Part | e_tail_swift | Plasma Swift Tail (`e_tail_swift_sk1`) | Speed 2%  stack:10 on the worm | part icon |
| Part | l_arm_guard | Quantum Guard Hammer (`l_arm_guard_sk1`) | DamageTaken -30  until_turn on the worm | part icon |
| Part | l_arm_strike | Quantum Strike Cannon (`l_arm_strike_sk2`) | primed next def +100% | part icon |
| Part | l_body_keen | Quantum Keen Shell (`l_body_keen_sk2`) | sure crit x1  | part icon |
| Part | l_body_swift | Quantum Swift Shell (`l_body_swift_sk2`) | Speed 3%  stack:5 on the worm | part icon |
| Part | l_head_fury | Quantum Fury Helm (`l_head_fury_sk1`) | primed next rage +100% | part icon |
| Part | l_head_keen | Quantum Keen Helm (`l_head_keen_sk1`) | sure crit x3  | part icon |
| Part | l_head_strike | Quantum Strike Helm (`l_head_strike_sk2`) | primed next hit +100% | part icon |
| Part | l_legs_fury | Quantum Fury Legs (`l_legs_fury_sk1`) | Dodge 20  until_turn on the worm | part icon |
| Part | l_legs_guard | Quantum Guard Legs (`l_legs_guard_sk2`) | Dodge 3  until_dodge;stack:5 on the worm | part icon |
| Part | l_legs_keen | Quantum Keen Legs (`l_legs_keen_sk1`) | CritDamage 10  stack:5 on the worm | part icon |
| Part | l_legs_mend | Quantum Mend Legs (`l_legs_mend_sk1`) | Regen 1  stack:5 on the worm | part icon |
| Part | l_legs_mend | Quantum Mend Legs (`l_legs_mend_sk2`) | HealReceived 100  until_turn on the worm | part icon |
| Part | l_legs_strike | Quantum Strike Legs (`l_legs_strike_sk1`) | primed next hit +100% | part icon |
| Part | l_legs_swift | Quantum Swift Legs (`l_legs_swift_sk1`) | Speed 5%  stack:5 on the worm | part icon |
| Part | l_tail_keen | Quantum Keen Tail (`l_tail_keen_sk1`) | CritChance 10  until_crit on the worm | part icon |
| Part | l_tail_strike | Quantum Strike Tail (`l_tail_strike_sk1`) | Atk 3%  stack:10 on the worm | part icon |
| Part | myth_ashwalkers | Caldera Walkers III (`myth_ashwalkers_aw3`) | Dodge 10  stack:3 on the worm | part icon |
| Part | myth_ashwalkers | Ashwalkers III (`myth_ashwalkers_sk3`) | Dodge 5  stack:4 on the worm | part icon |
| Part | myth_backlash_hammer | Worldbreaker Hammer III (`myth_backlash_hammer_aw3`) | CounterChance 50  until_turn on the worm | part icon |
| Part | myth_backlash_hammer | Backlash Hammer III (`myth_backlash_hammer_sk3`) | CounterChance 25  until_turn on the worm | part icon |
| Part | myth_deadeye_visor | Omniscope Visor II (`myth_deadeye_visor_aw2`) | CritChance 3  stack:15 on the worm | part icon |
| Part | myth_deadeye_visor | Deadeye Visor II (`myth_deadeye_visor_sk2`) | CritChance 2  stack:15 on the worm | part icon |
| Part | myth_flicker_treads | Phantom Treads I (`myth_flicker_treads_aw1`) | ComboChance 35  next_turn on the worm | part icon |
| Part | myth_flicker_treads | Phantom Treads II (`myth_flicker_treads_aw2`) | Dodge 4  until_turn;stack:5 on the worm | part icon |
| Part | myth_flicker_treads | Flicker Treads I (`myth_flicker_treads_sk1`) | ComboChance 20  next_turn on the worm | part icon |
| Part | myth_flicker_treads | Flicker Treads II (`myth_flicker_treads_sk2`) | Dodge 2  until_turn;stack:5 on the worm | part icon |
| Part | myth_storm_coil | Tempest Coil II (`myth_storm_coil_aw2`) | ArcDamage 3  stack:20 on the worm | part icon |
| Part | myth_storm_coil | Storm Coil II (`myth_storm_coil_sk2`) | ArcDamage 2  stack:20 on the worm | part icon |
| Alien | alien_clackclaw | Snap Back (`ask_clackclaw`) | CounterChance 5 3r  on the worm (levels 1–10: 10 variants) | alien portrait |
| Alien | alien_mercurix | Quicksilver (`ask_mercurix`) | Atk 5%  stack:10 on the worm (levels 1–10: 10 variants) | alien portrait |
| Alien | alien_nebulisk | Starlight Eye (`ask_nebulisk`) | CritChance 3  stack:3 on the worm; CritDamage 10  stack:3 on the worm (levels 1–10: 10 variants) | alien portrait |
| Alien | alien_whirrbit | Whirl (`ask_whirrbit`) | ComboChance 5 3r  on the worm (levels 1–10: 10 variants) | alien portrait |

| Part | e_arm_strike | Plasma Strike Cannon | primed next hit +50% | part icon |
| Part | e_head_strike | Plasma Strike Helm | primed next hit +100% | part icon |
| Part | l_head_strike | Quantum Strike Helm (sk2) | primed next hit +100% | part icon |
| Part | l_legs_strike | Quantum Strike Legs | primed next hit +100% | part icon |
| Part | l_arm_strike | Quantum Strike Cannon (sk2) | primed: next hit ignores 100% DEF | part icon |
| Part | l_head_fury | Quantum Fury Helm | primed next rage attack +100% | part icon |
| Part | e_legs_keen | Plasma Keen Legs | 1 sure crit | part icon |
| Part | l_body_keen | Quantum Keen Shell (sk2) | 1 sure crit | part icon |
| Part | l_head_keen | Quantum Keen Helm | 3 sure crits | part icon |

Every source has an icon: no buff art is missing.
