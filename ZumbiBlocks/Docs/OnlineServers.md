# Servers on the internet

*Versão em português: [OnlineServers.pt-BR.md](OnlineServers.pt-BR.md)*

The game is ready to show matches of the internet in its server list. This part is **off** until you turn it on, because
everyone who builds the game has to use their own Unity account.

| | Off (default) | On |
| --- | --- | --- |
| Alone, local network and by IP | Yes | Yes |
| Server list | Local network only | Local network and internet |
| Friends over the internet | The host opens a port on the router | No open ports, through the list or a code |
| Unity account | Not needed | Needed, only by who builds the game |

Players never create an account.

## Turning it on

Open the project in Unity and go to **ZumbiBlocks > Online Servers**. The window shows what is done and what is missing.

1. **Install the package.** Click **Install** and wait for Unity to finish. It is the official package *Multiplayer Services*.
2. **Link the project to your account.** Click **Open Services settings** (the same as **Edit > Project Settings > Services**).
   Sign in to Unity, choose your organization and create a new cloud project.
   - If it says "You are signed out", click **Sign in...**, which opens the login of the Unity Hub.
   - If a project that is not yours is already there, unlink it first, or click **Remove the id**. Otherwise the matches count for someone else's account.
3. **Try it.** Press Play and open **Start Game > Join server**. It should say "No servers found".
   If it says "The internet servers are not available", see the table at the end.
4. **Build the game** in **File > Build Profiles**. The configuration goes with it.

To play together everyone needs the same build: the matches of a cloud project only appear in games built with that project.

## Playing

- **Create:** **Start Game > Create server**, with **Play over the internet** on.
- **Join from the list:** **Join server**. The column **Where** tells whether a match is on the internet or local.
- **Join with a code:** the host presses Esc during the match and shares the code. The friend uses **Join with a code**.
- **Private match:** turn **Show in the server list** off. It only opens with the code.

## Cost

Unity has a free tier. In December 2026 it covered, per month, an average of 50 players connected at the same time and
150 GiB of Relay traffic. Above that Unity charges the owner of the cloud project. The numbers change: check them with the
button **Limits and prices** of the window.

## Before you distribute

- **The source of the project:** unlink your account in **Project Settings > Services**. Then open **Online Servers**: if it says
  the files still carry an id, click **Remove the id**. It is not a password, but people who build with it use your quota.
- **The built game:** the service creates an anonymous account for each player and keeps it on their computer. Say so in the
  privacy notice of the game.

## Common problems

| What happens | What to do |
| --- | --- |
| There is no button **Join with a code** | The package is not installed or the project is not linked. See the window **Online Servers**. |
| "The internet servers are not available" | Check the connection and the Console of Unity, which shows the reason. Also check in Unity Cloud that the project exists and that Relay and Lobby are available to it. |
| "This server could not be joined" | The match closed, is full, or the code is wrong. |
| "The server uses a different version of the game" | Both players need the same version. |
| A match that crashed is still in the list | Wait. The service takes about a minute to remove a match whose host disappeared. |
| Two copies on one computer cannot join the same match | Start the second one with `ZumbiBlocks.exe -profile second.json`, so it has its own account. |

## Turning it off

Click **Remove** in the same window. The game goes back to the local network.

## For programmers

- `IOnlineService` (`Scripts/Gameplay/Session`) is all the game knows about the service. `GameSession.Online` holds the one in use.
- `UnityOnlineService` (`Scripts/Online`) is the version for Unity. Its assembly only compiles when the package is installed.
- To use another service, such as Steam or your own server, write another class with that interface and set it in
  `GameSession.Online` before the first scene.
- The host still decides: password, version, room and bans are checked there. Over the internet a ban uses the anonymous
  account, so a player who deletes the data of the game can come back.
