# Hunter runtime art connection

Authorized: connect approved Hunter lava/platform art in actual final-boss fights, including darker floors and luminous gray lava. Keep first and second boss assets and unrelated in-progress changes intact.

1. Add regression checks for serialized final-boss art references and separate 18%/30% lava coverage. Run failing checks in an isolated Unity copy.
2. Add Hunter-only catalog/reference selection to WardenLavaMap and InspectorObservationMap. Preserve the original art fields and ordinary boss paths.
3. Share the Hunter lava layout with rendering and damage; use 18% coverage, gray molten material and thin gray banks. Preserve default Warden coverage and orange material.
4. Build a Hunter InspectorMapArt adapter from the produced catalog. Connect the actual sensor prefab (including faint Wisp) without changing platform count, immunity or relocation behavior.
5. Install references into the existing map prefabs without opening or saving Main. Regenerate only Hunter molten material from image_gen and preserve original art.
6. Run focused editor/play-mode coverage, effect/immunity/removal regressions, and capture actual runtime views. Report actual verification limits.
