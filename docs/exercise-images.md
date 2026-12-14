# Exercise images

An exercise can have up to four images (slots 0 to 3), stored in `exercise_catalog_images` and served by
`GET /api/v1/exercises/{id}/images/{slot}`. Images enter the catalog in three ways, all validated by
`ExerciseImageRules`: WebP, PNG or JPEG detected from the file signature (the declared type is not trusted),
at most 1 MB each.

| Origin | `source` / `origin_system` | Behavior |
|---|---|---|
| DietoExpress import | `repdb-free` or curated / `DietoExpress` | Refreshed by later imports, with RepDB attribution |
| Seed shipped with the API | `trazo-curated`, `repdb-free` or `everkinetic-cc-by-sa` / `TRAZO` | Fills empty slots and replaces only what the manifest names |
| Upload from the console | `trazo-upload` / `TRAZO` | Replaces any image and is never touched by imports |

## Rights

An image is distributed only when its origin and the right to distribute it in a commercial app are known. TRAZO's own
work is marked as such; anything else needs a source and a licence written down. When that cannot be shown, the image is
replaced or removed: no image is better than a doubtful or a wrong one, and one exercise's picture is never used for another.

| `source` | What it is | Licence | Credit shown with the image |
|---|---|---|---|
| `repdb-free` | [RepDB](https://repdb.co) free tier | [RepDB Free Tier v1.0](https://github.com/RepDB/exercise-dataset/blob/main/LICENSE-DATA.md): commercial use inside apps with attribution, no redistribution as a dataset, no generative derivation | Exercise data by RepDB (repdb.co) |
| `everkinetic-cc-by-sa` | Everkinetic drawings from Wikimedia Commons | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/): commercial use with attribution; adaptations stay under the same licence | Everkinetic, "adapted", CC BY-SA 3.0 |
| `trazo-curated` | Made for TRAZO | Own | None |

The API returns the credit with the image list (`attribution`) and in the `X-Image-Attribution` header of each image.

## Seed

Put files under `src/Trazo.Infrastructure/Seeds/exercise-images/{exerciseId}/{slot}.webp` and declare each one in
`provenance.json` beside those folders: source, author, licence, where it came from, what was changed and the SHA-256 of
the file. A shipped file without a matching entry, too large or not named after a slot makes startup fail, so it never reaches
production unnoticed. Folders for exercises that do not exist are ignored (and logged).

An entry with `download` has no file here: the server fetches it from that address (a fixed revision) and stores it only if
it has the declared hash. That is how RepDB images are used: its licence allows them inside the app, and this repository is
public. A failed fetch does not stop the start and is tried again at the next one.

The seed fills empty slots. It overwrites a stored image only if the seed itself wrote it, or if the entry lists that
image's SHA-256 under `replaces`; an image uploaded later from the console has another hash and is left alone. A file
removed from the seed removes the row the seed wrote for it.

Shipped now: `close-grip-bench-press` and `sumo-deadlift` (RepDB), `smith-machine-incline-bench-press` and
`walking-lunge` (Everkinetic). The first two and `walking-lunge` replace images of unknown origin; the third replaces a
RepDB picture that showed a seated shoulder press.

## Console

Training library, editor, **Images**: upload, replace or remove each slot. The editor keeps unsaved text edits while
images change.

## API

| Method | Route | Purpose |
|---|---|---|
| PUT | `/api/v1/admin/exercises/{id}/images/{slot}` | Body is the raw image; `400` if it is not a supported image, `413` over 1 MB |
| DELETE | `/api/v1/admin/exercises/{id}/images/{slot}` | Remove a slot |

Both return the updated exercise detail and require the `superadmin` role.

## Withdrawn generated illustrations

Schematic illustrations that were generated procedurally for 48 exercises were shipped in the seed and then withdrawn:
the figures were anatomically wrong and not good enough. The generator that produced them was removed from the
repository. The seed owns the rows it creates, so removing a file from `Seeds/exercise-images` also removes the row it
created in the database at the next startup (only rows the seed wrote and no longer ships;
uploads and imported images are never touched).

Some of those figures remain stored as SVG rows that came with a library import. The user endpoints serve only WebP,
PNG and JPEG, so they are no longer shown; the rows are not deleted.

Use the console only for images that meet the rule in "Rights"; an image from someone else goes through the seed, where its licence is recorded.
