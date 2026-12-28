# Physical device test plan: Xiaomi / HyperOS

Nothing here has been run on a physical device. Items marked **E** can be run on an emulator (and are covered by the Android CI where an automated test exists); items marked **D** need the real phone, because they depend on the manufacturer's battery, notification and permission layers.

| # | Area | Steps | Pass condition | E / D |
|---|---|---|---|---|
| 1 | Install | Install the closed-testing build from Google Play (not a sideloaded file) | Installs, opens, version shown in Settings matches Play | D |
| 2 | Sign-in | Google sign-in on a fresh install; kill and reopen | Stays signed in; a second launch does not ask again | E+D |
| 3 | Navigation | Plan, session, catalog, progress, settings; back gesture and the three-button bar | No dead ends; back behaves the same with both navigation modes | D |
| 4 | Training | Start a session, log sets (weight, repetitions, effort), finish | Totals correct; session shows as done in the plan | E |
| 5 | Dumbbell loads | Log a bilateral dumbbell exercise and a one-arm one; edit a logged set; reopen history | The number typed is the number shown everywhere (see `dumbbell-load-semantics.md`: there is no convention yet, so this step checks consistency only) | E |
| 6 | Offline | Airplane mode, log a whole session, reconnect | The sets sync once, none duplicated, none lost | E+D |
| 7 | Session recovery | Force-stop mid-session; reopen; also wait for the token to expire | Draft sets restored; sign-in renewed without losing the session | E+D |
| 8 | Rest timer / notifications | Start a rest timer, lock the screen, wait; grant and deny the notification permission; exact-alarm permission | Alert fires on time with the screen off after granting; denial degrades with a message, not a crash | D (HyperOS "Autostart" and battery saver kill timers) |
| 9 | Background | Lock the phone for 10 minutes during a session; switch to another app | Session and timer state intact on return | D |
| 10 | Display | Large font, dark and light theme, smallest and largest display size, notch/cut-out | No clipped text or overlapped buttons on the session and catalog screens | E+D |
| 11 | Languages | Switch to two or three languages with long words (German, Finnish) | No truncation of buttons | E |
| 12 | Premium and explanations | Open the explanation of an exercise on a Premium and a Free account; an older server answer (no route) | Free is not promised adaptation; "not offered yet" shows without retries | E |

Before the round on the phone: in HyperOS settings set Battery → TRAZO → *No restrictions* and enable *Autostart*; run steps 8 and 9 once with and once without it, and record both results, because that setting decides most failures on this family of devices.

Record for each step the build (version code from Play), result and a screenshot of any failure.
