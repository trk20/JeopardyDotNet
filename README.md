[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

# JeopardyDotNet

Jeopardy-style trivia game for playing on local networks, with both client and server written in C#.

![The board on a TV partway through a game, with three teams' scores below it](docs/screenshots/board.png)

Typical setup:

- The board goes on a TV
- Teams buzz in from their phones
- The host controls the game from a browser.

Nobody has to install anything: players scan a QR code to join.

Server is ASP.NET Core, browser side is compiled to WebAssembly with [NetWasm.UI](https://github.com/matengo/NetWasm.UI), using only minimal JS interop where needed for sound, WebSockets, and local storage. Server and clients talk to each other via [MagicOnion](https://github.com/Cysharp/MagicOnion) streaming hubs (bridged over WebSocket). The server runs one game at a time, with the current game state kept in memory.

> **Unofficial fan project.** Not affiliated with, sponsored by or endorsed by Jeopardy Productions, Inc., Sony Pictures Television or anyone else involved in the show. "Jeopardy!" is a trademark of its owner. This project does not include any clues, audio or video from the show.

## How a game works

- Players join the game and form teams. Each team has a leader, responsible for entering their team's wagers and the answer for Final Jeopardy.
- Any player on the team in control can pick a clue. The host reads it out, then opens the buzzers.
- Any player can buzz for their team. If they answer correctly, their team earns the clue's value and can select the next clue. A wrong one costs half the value and locks the team out of buzzing for that clue.
- Buzzing before the host opens the buzzers locks that player's buzzer for a quarter of a second.
- One clue, chosen at random, is a Daily Double.
- There's a single game round, followed by Final Jeopardy (no Double Jeopardy round).
- The host sets the pace - there are no timers, and the host can cancel an accidental buzz, correct scores, or skip to Final Jeopardy.
- Players who lose their connection get their seat back when they reconnect.

## Screenshots

### On the TV

|  |  |
| --- | --- |
| ![Lobby with a QR code and the teams that have joined](docs/screenshots/lobby.png)<br>Lobby | ![A clue, with the name of the player who buzzed in](docs/screenshots/clue-answering.png)<br>A player buzzes in |
| ![Daily Double title with the category and the team wagering](docs/screenshots/daily-double.png)<br>Daily Double | ![Podium with the winning team and final scores](docs/screenshots/game-over.png)<br>Final scores |

### On players' phones

| Picking a clue | Buzzing in | Final Jeopardy |
| --- | --- | --- |
| ![Clue grid on a phone](docs/screenshots/phone-pick.png) | ![Clue and buzzer on a phone](docs/screenshots/phone-buzzer.png) | ![Final Jeopardy clue and answer field on a phone](docs/screenshots/phone-final.png) |

### For the host

![Host page with the clue, its answer, buttons to judge the response, and controls for each team](docs/screenshots/host.png)

## Setup

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download). The NetWasm SDK and other packages are restored from NuGet on the first build.

```sh
dotnet run --project Jeopardy.Server
```

Then open http://localhost:5203:

| Page | For |
| --- | --- |
| `/board` | The TV or projector. It shows a QR code that phones scan to join. |
| `/host` | The host's controls. Only one host can be connected at a time, and you can [set a password](#host-password). |
| `/` | Normal players. |

If you're making changes to the code, use `dotnet watch --project Jeopardy.Server --no-hot-reload` instead, which rebuilds and reloads the pages when a file changes.

## Playing on a local network

By default, the server only listens on localhost. To let players connect over LAN, start a Release build with the `party` profile, which listens on every network interface:

```sh
dotnet run -c Release --project Jeopardy.Server --launch-profile party
```

Use `-c Release` for a real game - the app runs slightly faster, and it's a [much smaller download](#download-size). To try out code changes on clients, the `lan` profile also listens on every network interface but keeps live reload: `dotnet watch --project Jeopardy.Server --no-hot-reload --launch-profile lan`.

The board can be opened at localhost on the machine running the server, but the QR code and the address under it will display the LAN address of the host machine regardless of whether it's opened on localhost or over LAN so that a single machine can both host the server and show the board at the same time without directing players to localhost.

If a firewall blocks the port, clients on the LAN can't connect. On Linux machines with ufw, the `tools/lan.sh` utility opens port 5203 to the local subnet and closes it again.

```sh
tools/lan.sh on      # allow the port from the local subnet, and print the board's address
tools/lan.sh off     # remove the rule
tools/lan.sh status
```

For other operating systems or firewall setups, you'll need to manually allow traffic on port 5203 from the local network.

### Browser download size

What a browser downloads when it first opens a page:

| Build   | Size                         |
| ------- | ---------------------------- |
| Release | ~0.55 MB                     |
| Debug   | ~34 MB, mostly debug symbols |

The board's client also downloads any [sounds](#sound) you've added, but the players and the host don't.

Release builds compress the client's files ahead of time with gzip at its highest level. Brotli would make them smaller still (~0.41 MB), but browsers only accept brotli over HTTPS or from localhost, so normal players connecting over plain HTTP wouldn't benefit from it.

### Host password

Anyone on the network can open `/host` if the host isn't already connected. To keep players from grabbing the host controls by guessing the URL, start the server with a password so that only someone with the password can connect as the host:

```sh
dotnet run -c Release --project Jeopardy.Server --launch-profile party -- --HostPassword=cake
```

Then join as the host from `/host?password=cake`. You can also set it with the `HostPassword` environment variable. It's sent unencrypted, so don't use a real password.

## Boards

A board is a single C# file in [boards/](boards). To add another one, copy [Quick.cs](boards/Quick.cs), rename the class and its `Id`, write your clues, and restart the server if it was running. The server finds all the boards present in the folder, so your new board will become available for the host to select.

Every board except the two examples is gitignored.

## Sound

Sounds are not included in the project to avoid committing copyrighted music and sound effects. To add your own, put any of these files in `Jeopardy.Client/local-sounds/` (gitignored), and rebuild. If a sound is missing, the board will be silent at that point in the game.

| File | Plays |
| --- | --- |
| `rolling-starter.mp3` | While the first team is picked |
| `this-is-jeopardy.mp3` | When the board first appears, until a clue is picked |
| `choose-question.mp3` | When a clue is picked |
| `think.mp3` | On a loop while buzzers are open and during the Final Jeopardy clue |
| `buzz.mp3` | When someone buzzes in |
| `correct.mp3` | When an answer is judged correct |
| `incorrect.mp3` | When an answer is judged incorrect |
| `no-answer.mp3` | When the host closes buzzers and nobody has answered |
| `daily-double.mp3` | When the Daily Double is revealed |
| `outro.mp3` | When the game is over |

`think.mp3` loops between two times set in [BoardSounds.cs](Jeopardy.Client/Interop/BoardSounds.cs). Change them to fit your recording if it has different timing.

Sounds are played at about the same loudness, so included files don't need to match in that regard. Browsers sometimes block sound until someone clicks the page, so the board asks for a click in the lobby to fix that when needed.

## How it works

The server owns the game state. Browsers send it commands through the MagicOnion hub for their role, and the server sends them a new snapshot after every change. Each role gets its own selective version of the game state so answers aren't sent to the board or the players before they're supposed to be revealed. Reconnecting clients get sent a new snapshot to resume correctly.

Browsers can't make streaming gRPC calls, so the calls run over a WebSocket. [GrpcWebSocketBridge](https://github.com/Cysharp/GrpcWebSocketBridge) handles the server's end. The client's end uses [BrowserCallInvoker.cs](Jeopardy.Client/Interop/BrowserCallInvoker.cs) because the standard .NET gRPC client needs sockets that are unavailable to NetWasm in a browser.

```mermaid
flowchart LR
    subgraph Clients["Browsers (WASM)"]
        TV[Board]
        Host[Host]
        Phone[Players]
    end
    subgraph Server["Server (ASP.NET Core)"]
        Socket[Hub for each role] -->|commands| Actor["Game actor<br/>one command at a time"]
        Actor <--> Rules["Game rules<br/>pure functions"]
        Actor --> Projection["Snapshot for each role"]
        Projection -->|snapshots| Socket
        Boards[Boards] --> Actor
    end
    Clients <-->|"MessagePack over<br/>gRPC and WebSocket"| Socket
```

### Game states

Labels show what moves the game on. The host does everything except where noted otherwise.

```mermaid
stateDiagram-v2
    [*] --> Lobby
    Lobby --> FirstPick: start game
    FirstPick --> Board: continue

    Board --> ClueSelected: team in control or host picks a clue
    Board --> FinalJeopardy: skip to final
    ClueSelected --> Reading: continue
    ClueSelected --> DailyDoubleWager: continue, Daily Double

    Reading --> BuzzersOpen: open buzzers
    BuzzersOpen --> Answering: player buzzes
    BuzzersOpen --> Revealed: close buzzers
    Answering --> BuzzersOpen: wrong, or buzz cancelled
    Answering --> Revealed: right, or every team was wrong

    DailyDoubleWager --> DailyDoubleAnswering: leader or host enters wager
    DailyDoubleAnswering --> Revealed: judge

    Revealed --> Board: continue
    Revealed --> FinalJeopardy: continue, no clues left
    FinalJeopardy --> GameOver: every team judged
    GameOver --> Lobby: new game
```

Final Jeopardy has its own steps:

```mermaid
stateDiagram-v2
    [*] --> Category
    Category --> Wagering: continue
    Wagering --> Clue: close wagers
    Clue --> Judging: close answers
    Judging --> Verdict: judge a team's answer
    Verdict --> Judging: continue, teams left
    Verdict --> [*]: continue, every team judged
```

### Projects

| Project | Contents |
| --- | --- |
| [Jeopardy.Server](Jeopardy.Server) | Game rules, hubs and hosting of the client |
| [Jeopardy.Client](Jeopardy.Client) | Board, host and player pages |
| [Jeopardy.Shared](Jeopardy.Shared) | Hub interfaces, commands and snapshots that the server and client share |
| [Jeopardy.Tests](Jeopardy.Tests) | Tests of the rules, the protocol and a running server |

Run the tests with:

```sh
dotnet test --solution Jeopardy.slnx
```

## License

[MIT](LICENSE). The fonts and packages have their own licenses, listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). In particular, building the project uses the NetWasm compiler, which is free for personal and open source use, but isn't open source itself.
