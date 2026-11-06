# River mood image, toon-shaded (v2)

Mood reference for chapter 3 (the river, calm rowing part). Not game art; nothing here is imported by Unity.

- `prompt_river_calm_v2.txt`: the prompt. It refers to the reference images as Image 1 to 7.
- `refs/`: reference images, numbered in the order they are sent.
- `../gen_nanobanana.py`: calls the Gemini API (standard library only). Key from `GEMINI_API_KEY_HMIND`.
- `run.sh MODEL TAG`: one 1K 16:9 image into `out/`.

List the image models first with `python3 ../gen_nanobanana.py --list`.
