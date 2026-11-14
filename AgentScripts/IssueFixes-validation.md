# Screenshot issue list — implementation and validation

- Look sensitivity is an integer slider from 0 to 100. Existing sensitivity is mapped into the new range; the multiplier applies to mouse and touch look.
- The match room label now has a separate ROOM caption, compact background, and truncation for long names.
- Overhead player names have bold text, sizing limits, ellipsis, an outline, lighter team colors, and distance fading.
- Damage totals cannot be rolled back by delayed host property echoes. Hits on child colliders resolve to the owning health component. The existing actual-health damage calculation and final-hit ordering are retained.
- The player scoreboard has separate aligned player/kills/damage columns, team colors, a local-player highlight, and kill ranking. Score headers identify Blue and Red.
- Mobile sprint is an explicit tap toggle with an active highlight. Forward joystick input no longer starts sprint automatically. Opening menus, losing focus, and reset clear it.
- Blue and Red player prefabs now sprint at 6.4 units/second, down from 8. Diagonal movement is normalized.
- The lobby lists open rooms with free slots, supports case-insensitive name search, and joins selected rooms without creating a replacement room. Started matches close and disappear from listings.
- Room > Invite Friends sends invitations through the existing Unity Friends service. Recipients accept or dismiss them in their lobby. Invitations expire after five minutes, carry game version and Photon region, and acceptance can reconnect to the sender's region. No external messages were sent during development.

## Checks completed

- Unity compilation and modified UXML imports passed.
- Both team prefab speeds verified, including inherited Red settings.
- Play-mode test confirmed stale network echoes cannot reduce host damage/kills.
- Existing damage regression suite passed: 10 kills = 1000 damage, lethal final hit included in results, overkill excluded, remote combined damage/kill event ordering, invariant fractional serialization.
- Play-mode tests passed for integer slider limits, walking with the forward joystick, sprint toggle persistence/highlight/reset, and an advancing player loop.
- Room-cache tests passed for incremental additions, removals, full rooms, and closed rooms.
- Room rows rendered and case-insensitive search passed in a runtime UI preview.
- Invitation payload serialization round-trip passed.
- A disconnect during the host timer's pending wait exits cleanly before accessing room properties.
- HUD, scoreboard, and room-browser screenshots visually reviewed.

## Live verification remaining

Use two signed-in friend accounts to confirm invitation delivery, acceptance across Photon regions, and real multiplayer room discovery. Offline and simulated event tests do not prove service delivery.
