# Exercise catalog API

The exercise catalog is exposed to the Android client and other first-party clients through the versioned REST API.

## List and search

`GET /api/v1/exercises`

Query parameters:

| Parameter | Meaning |
| --- | --- |
| `q` | Case-insensitive partial match against Spanish name, English name or Spanish description |
| `movementPattern` | Exact movement-pattern filter |
| `difficulty` | Exact difficulty filter |
| `experience` | Exact minimum-experience filter |
| `equipment` | Matches an entry in `requiredEquipment` (all listed requirements are AND conditions for availability) |
| `muscle` | Matches a primary or secondary muscle |
| `page` | 1-based page number; defaults to 1 |
| `pageSize` | Results per page; defaults to 30 and is capped at 100 |

Each exercise (list and detail) carries `loadMode`: `External`, `Bodyweight`, `BodyweightLoadable` or `Assisted`. It says what the weight of a set means (see `planning-engine.md`); `isBodyweight` stays.

Each exercise also carries `dumbbellCount` (nullable): `2` when the exercise is done with two independent dumbbells (the weight of a set is that of EACH), `1` when it uses a single dumbbell, `null` when it is not a dumbbell exercise or is not classified. See `dumbbell-load-convention.md`.

Example:

```http
GET /api/v1/exercises?q=press&movementPattern=HorizontalPush&page=1&pageSize=30
```

The response contains `items`, `page`, `pageSize`, `totalCount` and `totalPages`. Results are ordered by descending selection priority, then Spanish name and stable ID. Invalid pagination or overlong filter values return HTTP 400.

List items intentionally omit long instructions and tips. Use the detail endpoint when the user opens an exercise.

## Complete active catalog

`GET /api/v1/exercises/all`

Returns every active exercise in one response, ordered by Spanish name and stable ID. Each item has the same complete metadata as the detail endpoint, including `requiredEquipment`. This endpoint is intended for first-party catalog audits and consumers that need the complete authoritative exercise list; it is not paginated.

## Exercise detail

`GET /api/v1/exercises/{id}`

Returns the full exercise description, instructions, tips, equipment, movement pattern, muscle groups, suitability and selection priority. Returns HTTP 404 when the ID is not present.

## Images

The existing image endpoints remain separate so clients can lazy-load image slots:

- `GET /api/v1/exercises/{id}/images` — available slots and attribution.
- `GET /api/v1/exercises/{id}/images/{slot}` — image bytes.

RepDB attribution is returned when an image originates from RepDB.

## Access and trust boundary

These read-only catalog endpoints are currently public. They expose catalog data only; they do not expose user information or administrative operations. User-specific training data and all write operations must be protected by authentication and authorization before they are added.

## Filter options

`GET /api/v1/exercises/options` (public, cacheable with `ETag` and `Cache-Control: public, max-age=300`) returns the vocabulary of the filters,
derived from the active catalog: `movementPatterns`, `muscles`, `equipment`, `experienceLevels` and `difficulties`. The equipment vocabulary is derived exclusively from `requiredEquipment`, never the legacy descriptive `equipment` field. Generic `machine` is not a valid equipment requirement; each machine must use a specific stable identifier. Each option is an object `{ key, label, count }`. `key` is the stored value and is what the list filters accept (stable); `label` is Spanish; `count` is the number of exercises.
`parameters` names the query parameter fed by each list. A value without a known Spanish label gets a readable fallback.

Subscription access: `GET /api/v1/exercises*`, the images and this endpoint are public; only `/api/v1/plans/*` requires an active subscription when "Require a subscription" is on.
