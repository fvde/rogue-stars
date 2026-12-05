# Biome weather

Owner 2026-12-05: "what would also sell the gas giant (and other biomes) is a weather system, with wind or rain blowing into
realistic direction, sometimes changing direction, moving smaller particles. Try it. And propose weather for all current biomes."

## How it works (built)

`PlanetWeather` (client, `World/Terrain/PlanetWeather.cs`), run by the planet's scenery view round the camera's spot:

- **One wind per planet.** It blows along the ground (a heading round the ground's up) and **gusts** (its speed drifts
  between the preset's min and max). Every ~`TurnEvery` seconds (± 40 %) it **turns** 50–140° and eases into the new heading
  over a few seconds; meanwhile it wavers a little. All layers share it, so rain, dust and motes always agree.
- **Layers** of particles born in a flat box round the spot, each taking its share of the wind and falling (or rising) at
  its own speed: round motes, the pack's own particles (ash, mist, drift, dust) or **streaks** stretched along their motion
  (rain, wind lines). Some come in **showers** (a drizzle between downpours).
- Off on the low graphics setting, about half the particles on medium. It replaces the old plain ash drift on biomes that
  have weather.

## Built (biomes with a 3D ground)

| Biome | Weather | Layers | Wind |
|---|---|---|---|
| Gas Giant | **Storm winds** | pale motes racing, long wind streaks (faster than the wind in gusts), orange gas wisps rolling along the cloud tops | strong, 3–8, turns every ~22 s |
| Lava Fields | **Hot ash winds** | grey ash flakes tumbling down, embers swept up off the ground | 1.5–4.5, ~30 s |
| Toxic Swamp | **Poison rain** | green rain slanting with the wind, in showers; low mist rolling over the bog | light, 1–3, ~35 s |
| Shipwreck | **Dust storm with static** | dust on the wind, grit streaks in bursts, now and then a violet static spark | 2.5–6.5, ~20 s |

## Proposed (with each biome's 3D pack)

| Biome | Weather | What moves |
|---|---|---|
| Cloud Isles | **Trade winds** | white cloud puffs drifting below the islands, feathers and seed fluff, a soft rainbow-lit drizzle now and then |
| Space Station | **Vent leaks and debris** | no air outside: slow-spinning hull flakes and sparks drifting in zero g, gas jets from vents that change with the "wind" of the station's spin |
| Seabed | **Currents** | the wind becomes the current: plankton motes, bubbles rising, sand ribbons sweeping along the floor, kelp bits tumbling |
| Alien Jungle | **Spore monsoon** | warm heavy rain in showers, glowing spores and pollen drifting between them, leaves torn off in gusts |
| Clockwork City | **Soot and steam** | soot flakes on the wind, steam puffs blown flat, brass shavings glinting |
| Desert Ruins | **Sandstorm** | sand streaks low and fast, dust veils, tumbling dry brush; calm spells between storms |
| Ice Shelf | **Blizzard** | snow driven sideways in gusts, ice crystals glittering, spindrift streaming off the ridges |
| Neon City | **Acid rain** | neon-tinted rain streaks catching the signs' light, steam from the street, drifting holo-flyers |
| Mushroom Forest | **Spore drift** | big slow glowing spores floating and swirling, light misty drizzle |
| Crystal Cave | **Crystal motes** | no wind outside: faint air currents carry glittering shards and light motes; occasional dripping water |
| Coral Reef | **Warm currents** | bubbles, fish-food motes, sand puffs, swaying particles in a gentle current |
| Candy Planet | **Sugar snow** | sprinkles and sugar flakes falling, cotton-candy fluff drifting, a sweet drizzle of syrup drops now and then |
| Frozen Future | **Ion storm** | fine ice dust in a fast wind, blue static arcs, frost particles glinting |

Each needs only its pack's particle sprites (or the soft mote) and a preset in `WeatherPreset.For`.
