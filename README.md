<p align="center"><img src=".github/icon.png" width="96" alt="VitaGrade"></p>

# VitaGrade

**Built to survive life.**

Small apps for the daily things: habits, tasks, training, food, notes, money, news and a bit of luck. Each one does a single job and turns it into a game, with you as its hero.

## Apps

| | App | What it does | Motto |
|---|---|---|---|
| <img src="https://raw.githubusercontent.com/AntreasKouloumis/HabitHell/main/.github/icon.png" width="32" alt=""> | [HabitHell](https://github.com/AntreasKouloumis/HabitHell) | A habit tracker that makes finishing a habit feel huge and ignoring it feel bad. | Your eternal damnation, with daily rewards. |
| <img src="https://raw.githubusercontent.com/AntreasKouloumis/TaskTuxedo/main/.github/icon.png" width="32" alt=""> | [TaskTuxedo](https://github.com/AntreasKouloumis/TaskTuxedo) | A to-do list you talk to. Your voice never leaves the device. | You've been activated, snoozing is treason. |
| <img src="https://raw.githubusercontent.com/AntreasKouloumis/GammaGains/main/.github/icon.png" width="32" alt=""> | [GammaGains](https://github.com/AntreasKouloumis/GammaGains) | A gym log that turns every set into points. Your opponent is a clone, as strong as your last workout. | Side effects may include ripped sleeves. |
| <img src="https://raw.githubusercontent.com/AntreasKouloumis/EyeballEats/main/.github/icon.png" width="32" alt=""> | [EyeballEats](https://github.com/AntreasKouloumis/EyeballEats) | A loose food tracker. Guess the calories on your plate, then let the eye read it. | Eat with your eyes, track with your gut. |
| <img src="https://raw.githubusercontent.com/AntreasKouloumis/DuckyDraft/main/.github/icon.png" width="32" alt=""> | [DuckyDraft](https://github.com/AntreasKouloumis/DuckyDraft) | A notes app and brainstorming game. Two notes explode into one new invention. | Jot it like it's hot. |
| <img src="https://raw.githubusercontent.com/AntreasKouloumis/SumSaver/main/.github/icon.png" width="32" alt=""> | [SumSaver](https://github.com/AntreasKouloumis/SumSaver) | Shows where your money really goes, and pays you for every bullet you dodge. | Live within your means, medians and modes. |
| <img src="https://raw.githubusercontent.com/AntreasKouloumis/WiseSnack/main/.github/icon.png" width="32" alt=""> | [WiseSnack](https://github.com/AntreasKouloumis/WiseSnack) | An endless bowl of fortune cookies, some of them yours. One in twenty is golden. | Answer lies within, the cookie that is. |
| <img src="https://raw.githubusercontent.com/AntreasKouloumis/BunkerBugle/main/.github/icon.png" width="32" alt=""> | [BunkerBugle](https://github.com/AntreasKouloumis/BunkerBugle) | A daily newspaper with one word of every headline blacked out, and a board for your theories. | Need-to-know basis, now opt-in. |

## The game

| App | You are | You earn |
|---|---|---|
| HabitHell | The demon hunter Hell wants most | Halos |
| TaskTuxedo | The agent SNOOZE fears most | Actions |
| GammaGains | The perfect mutant | Gains |
| EyeballEats | The mad scientist who invented the cybernetic eye | Nutrients |
| DuckyDraft | The most original mind left on Earth | Eurekas |
| SumSaver | The genius who found the formula of saving | Phews |
| WiseSnack | The warrior monk of forbidden wisdom | Crumbs |
| BunkerBugle | The whistleblower the CEOs cannot catch | Leaks |

All eight have a daily streak with freezes, a year of days on one map, a character with a wardrobe, and achievements. Nothing is bought with real money, and the currencies never mix.

## The hub

VitaGrade is also an app of its own: one bubble or tab that holds all the others.

- **Android:** tap the hub bubble and the bubbles of the installed apps jump out around it, each with its own badge. Tap one to open its page in a sheet. Hold TaskTuxedo, GammaGains or EyeballEats to talk. Drag the hub onto the cross to turn it off.
- **Windows:** the hub is a small tab that unfolds into a list of the apps on this PC, each with its badge. A click opens the app's page in the same window, and starts the app first if it is closed. The row above the page switches between the apps, and folding the hub puts everything away. Drag the tab by its name to put it anywhere. Right-click it and pick a corner under **Position** to bring it back with its padding. The gear in its header, or **Settings** behind a right click, opens the position, the padding and **Start with Windows**. The place is remembered, and the tab always stays whole on a screen.
- While the hub is on, the apps hide their own bubbles and tabs. They come back when you turn it off.
- The hub finds the apps by itself. It needs the versions of 31 December 2026 or newer, and an older app on Windows still opens in a window of its own.

| | Needs | Build |
|---|---|---|
| Windows | .NET SDK 9 or newer | `dotnet publish -c Release -o bin/out` in `windows` |
| Android 8 or newer | Android Studio | `build.bat` in `android` |

On Android, the hub and the apps have to be built on the same PC. The apps answer only to a hub that is signed with their own key.

## Where they run

| App | Browser | Windows | Android |
|---|---|---|---|
| All eight | Yes | Yes | Yes |
| The hub | No | Yes | Yes |

Each app has its own repo, and its README explains how to run it.

## License

MIT. Made by [Antreas Kouloumis](https://www.antreaskouloumis.com).
