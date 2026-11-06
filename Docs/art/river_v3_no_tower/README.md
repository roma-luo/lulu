# River mood image v3, no tower

Second pass after feedback on v2: no outlines, a short curved waterway, and lotus leaves that close over everything above.

- `prompt_river_calm_v3.txt`: the prompt. It refers to the reference images as Image 1 to 3.
- `run.sh MODEL TAG`: one 1K 16:9 image into `out/`. The API returns JPEG, so outputs are `.jpg`.
- References come from `../river_v2/refs/`, style only: `7_warm_light`, `5_greens_light`, `3_water`. The greybox and character sheet are game screenshots and are no longer sent; `6_render` is dropped because it has ink lines; `4_sky` is dropped because the sky is hidden.
