# Rogue Stars backlog

The owner's backlog. Source of truth for two things:

1. **Features** that need more specification, design and prompts before they are built.
2. **Known and deferred topics**: things that are open, parked or on hold on purpose.

**Playtest agents: read this file before reporting anything.** Do not report an issue that is listed under "Known and deferred" (mention it only if it got clearly worse or the screen changed so the entry is stale). Playtests only run when the owner asks.

Published as the "Rogue Stars Backlog" artifact; keep this file and the artifact in sync (the artifact is generated from this file).

## 1. Features that need specification

| ID | Feature | State | Notes |
|---|---|---|---|
| F1 | **Arena** | Needs spec + design + prompts | A first version exists in the rules (ArenaSystem, weekly league, tickets) but has no real design. Needs: matchmaking idea, rewards, the screen, art. |
| F2 | **Guilds** | Needs spec + design + prompts | A first version exists (GuildSystem, chat, marks, weekly shop). Needs: roles, guild goals/events, the screen, art. |
| F3 | **Permanent tile improvements** | Idea, needs spec | A special run event: pay a high price, or beat an extra-strong miniboss, to make a tile type slightly better forever (for example a bit more loot or a better chest chance on that tile). Needs: which tiles, how strong, how it stacks, how it shows on the board, a cap, how it relates to the Laboratory. |
| F5 | **Genes** | "Coming soon" | Breeding genes and the Gene Lab. Parked until the rest of breeding is settled. |
| F6 | **Weather and the worm visiting the plaza** | Idea (City doc section 7) | Not built. |
| F7 | **Run combat backgrounds and boss layouts** | Idea, needs spec + art | Enemy fights in a run get their own backgrounds (per biome), and boss fights exciting large layouts (owner, 2026-12-01). |
| F8 | **Actually curved planets** | Idea, needs spec + art | The planets should really look curved (owner, 2026-12-01). |
| F9 | **Breeding skills** | Needs spec + design | What breeding is for (owner, 2026-12-02): breeding skills. Until then breeding gives no shards and no copies; a released baby only gives some Grain back. Relates to F5 (genes). |

## 2. Known and deferred topics

| ID | Topic | Why it is open |
|---|---|---|
| D1 | **Part icons** (all 31 parts have no dedicated icon, and the client has no part-icon lookup: part tiles are text-only) | On hold until the general parts review; needs a code slot on every part tile as well as the art. |
| D2 | **Parts review**: Gear Cores as a second currency, the "Legs" slot on a legless worm | Owner review pending. |
| D3 | **Building "lights on" overlays**: at night the City lights a working building with a code-drawn warm glow | The 24 building sprites are imported (art import 4, each plate fitted to its 1x1 to 3x3 footprint); lit-window overlays per building are still an art task. |
| D4 | **13 of 21 alien species have no sprite** (coloured placeholders) | Art queue (3 approved, being imported). |
| D5 | **Skill icons**: skills show letters or stars | Art queue (skills-v2, about 160 icons). |
| D6 | **Shard Reactor screen** (empty state, selected chip colour) | Fix with the building UI work. |
| D7 | **Rolling shop offer names** ("Special Offer · Step N") | Rework later. |
| D8 | **Auto roll** | Comes later. |
| D9 | **Toast replacements still simplified**: egg crack on hatch, star row filling on the card, rarity sweep on part merge, NEW badge on event icon, hammering alien on construction sites, dust on empty caches | Polish pass. |
| D10 | **Casual players get the Laboratory late** (about day 77 to 110) | Owner accepted the friction; revisit with a first-time guarantee if needed. |
| D11 | **Hero and mount summon events have no 80/20 rule** | Their Mythic tier is only the featured item. |
| D12 | **Enemy, boss, event, mount, mini-game, status, currency and shop-pack art** | Art queue (see the art page). |
| D13 | **Playtest 0.1.251 findings** | Owner is reviewing; do not re-report. |
| D14 | **The cut-out sprite pedestal on the dice button is code-drawn** | The imported pedestal art does not fit the button shape. |
| D16 | **Camp mode (levels 6 to 14) is sparse**: large empty land, the pod sits behind the saucer | The pod has its own art now (art import 4); a tighter camp layout is still open. |
| D17 | **"Watch 1 ad" daily quest needs an "ads enabled" gate** | `d_ad` requires the Shop feature and hides while `ShopConfig.AdsDisabled` is set (the only ad notion the rules have). When ads ship, give it a real gate (ad gateway ready, ad placement available to the player) instead of the global flag. The early daily track (100 points) never depends on it. |
| D15 | **Animation** | Deferred completely (owner, 2026-11-26); code is behind `AnimSettings.Enabled` (false: static sprites, no taps, no Settings control). |

| D18 | **Menu UI redesign, remaining screens** | Menu audit: docs/design/menu-ui-audit.md. Worm, Shop, Laboratory, Aliens and Quests are being redesigned on a shared UI kit (docs/design/ui-kit.md). The rest waits: Observatory, Breeding Pen / Shard Reactor, Heroes + Mounts (merge into one layout), the "More" menu, Guild/Arena (F2/F1), run overlays and mini-games. |
| D19 | **Menu art kit** (P0 first): 27 currency icons, panel/card/modal frames, button skins (7 colours), rarity frames and gems, 13 hub icons, worm slot silhouettes, tab bar, headers, backgrounds, progress bars, shop pack illustrations (~16), Passes page ticket illustrations (5: `Art/Shop/Passes/<product id>`, monthly_pass, perm_no_ads, perm_daily_diamonds, gift_diamond_week, gift_token_week; one flat ticket object each), hero/mount portraits (9+9), rune icons | Art queue after the kit sprite names are fixed (see ui-kit.md). Currency icons are the most visible placeholder everywhere. |
| D20 | **Shop tab "Diamonds" wraps onto two lines** with 6 tabs | Fixed by the Shop redesign. |

## 3. How to use this file

- New idea or large feature: add a row to section 1.
- Something parked on purpose: add a row to section 2.
- When something ships, delete its row (the git history keeps it).
