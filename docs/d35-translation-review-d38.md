# Review of the D-35 translations (D-38)

Scope: the name, description, four instructions and two tips of `dumbbell-pullover` and `seated-dumbbell-overhead-tricep-extension` in the 28 translation files. The rest of the catalog was not re-translated and correct text was not rewritten. Keys, structure and counts are unchanged (4 instructions and 2 tips in every language, as in the Spanish source).

## Method and its limit

Each text was compared with the Spanish source (faithful to the execution, no technical cue added) and with the texts the same language already uses for similar exercises (dumbbell word, form of address, lumbar and back-support wording, naming of overhead triceps extensions and seated variants). **No native speaker reviewed these texts.** Corrections below are objective (spelling, grammar, wrong or inconsistent word) and were made by comparing with the existing catalog. Naturalness and the exact fitness register of every language remain unverified; a native review is still recommended and is listed as pending.

## Corrections

| Language | Problem | Correction |
|---|---|---|
| English | "Stop the range" is not idiomatic | "Stop the movement" |
| Portuguese | The two texts were in European Portuguese (tu form, old spelling "Pára", "zona lombar"); the whole catalog is Brazilian Portuguese (você, "lombar", "em um banco reto", "costelas recolhidas") | All steps and tips rewritten in the catalog's variant and wording |
| Norwegian | "huskevekt" while the catalog calls the dumbbell "manual" | "manual" in names, steps and tips |
| Galician | "mancuerna" (Spanish) while the catalog uses "mancorna"; "Deita" and "Séntate" instead of the catalog's "Déitate" and "Senta" | Corrected |
| Basque | Dumbbell written "pisu" (weight) instead of "mankuerna"; "Esertzen zaitez" against the catalog's "Eseri"; lumbar arch worded differently from the catalog | "mankuerna", "Eseri", "gerrialdea arkutu gabe"; names adjusted |
| Russian | "С слегка" (ungrammatical); informal imperatives where the catalog uses the polite form ("Лягте", "Сядьте", "держите"); "Пуловер" means a sweater (the gym term is "пулловер") | Corrected; the seated name now follows the catalog form "Разгибание рук из-за головы с гантелью сидя" |
| Greek | "πλατύς ραχιαίους" (wrong case; the catalog says "πλατείς"); "Πουλόβερ" means a sweater; "ο τρικέφαλος" as plural; "καθιστός" left as an adjective of nothing in the name; "πλάτη του πάγκου"; "την μέση"; "Άπλωσε" where the catalog uses "Τέντωσε" | Name now "Pullover με αλτήρα"; seated name "Καθιστές εκτάσεις τρικεφάλων…" (catalog pattern); the rest corrected |
| Turkish | Name left in English ("Dumbbell Pullover") while the catalog uses "Dambıl"; awkward first step; "kemerlemeden" (not used in the catalog) | "Dambıl Pullover"; first step and tip reworded with the catalog's "kavislenmeden" |
| Czech | "natažená" (wrong case for "hlavu"); masculine form "odlepil" where the catalog writes neutral "(a)" | "nataženou"; "odlepil(a)" |
| Slovak | Same gender issue | "odlepil(a)" |
| Serbian | "Pulover" means a sweater; "uvijanja" for arching of the lower back | "Pullover"; "bez izvijanja" with the catalog's "donji deo leđa" |
| Croatian, Bosnian | "slabinu/slabine" where the catalog says "donja leđa" / "donji dio leđa" | Aligned |
| Slovenian | "Pulover" means a sweater; "brez izbočenja" unnatural; "če rama moti" | "Pullover"; "ne da bi se ledveni del usločil" (catalog verb); "če čutiš nelagodje v rami" |
| Macedonian | "потпирач" while the catalog says "наслон"; lumbar wording unlike the catalog | "наслон"; "да не го извиваш долниот дел од грбот" |
| Finnish | "oireilee" is clinical language | "tuntuu kipua" |
| Italian | "tricipiti" (plural) for one muscle | "tricipite" |

Reviewed with no change: French, German, Catalan, Dutch, Danish, Swedish, Polish, Arabic, Japanese, Korean, Chinese.

## Doubts that could not be resolved without a native speaker

* Macedonian "Пуловер" (the sweater word) was kept; Macedonian gym usage was not verified.
* Basque "bizkarreko zabalean ahalezko azpimarra" (possible emphasis on the latissimus) is correct in structure but its register is unverified.
* Polish "Prostowanie przedramion" (forearm extension) in the seated name is anatomically fine but the catalog's overhead exercise says "ramion"; kept.
* Serbian "uvijanja" was kept in the catalog's own tips (it is the catalog's term); only the two exercises were checked against it.
* The description of the pullover says "possible emphasis on the lats". The evidence reviewed in `docs/pullover-decision-d38.md` shows that this emphasis is not selective. The description was not rewritten (it states a possibility, the exercise is not selectable, and changing the Spanish source would need all 28 languages again); this is recorded there.

## Tests

`D35TranslationReviewTests`: both exercises exist in the 28 files with the shape of the Spanish source; no empty text; no repeated text inside an exercise; no text shared between the two exercises (only "Repeat." may coincide); neither name is used by another exercise of the same language; the mistakes of the table cannot come back; the dumbbell is called what the rest of the language calls it. These tests check structure and the concrete mistakes found. They do not prove that the text is natural.
