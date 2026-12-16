# Contributing to Ryven

Thanks for wanting to help. Bug reports, ideas and pull requests are all welcome.

## Reporting a bug

1. Make sure you're on the [latest release](https://github.com/soax-labs/Ryven/releases/latest). Ryven updates itself when you launch Roblox.
2. Search the [open issues](https://github.com/soax-labs/Ryven/issues) to see if someone already reported it.
3. Open a new issue with the **Bug report** template and attach your latest log. You'll find it in `%LocalAppData%\Ryven\Logs`.

Security problems are different: don't open a public issue. Follow the [security policy](SECURITY.md) instead.

## Suggesting a feature

Open an issue with the **Feature request** template. Say what you want to do and why, not just the setting you'd add. Quick questions are faster on [Discord](https://discord.gg/raJBnFbeqf).

## Library content

Cursors, fonts, skyboxes and themes live in the `library` folder and are listed in `library/index.json`. When you add something:

- Only add content you made, or content whose license lets Ryven redistribute it. Say which in your pull request.
- Keep the same file layout and sizes as the existing entries of that type.
- Add a preview image so it shows up properly in the app.

## Working on the code

You need Windows and the [.NET 6 SDK](https://dotnet.microsoft.com/download/dotnet/6.0).

```
git config --global core.longpaths true
git clone --recurse-submodules https://github.com/soax-labs/Ryven
cd Ryven
dotnet build
```

The project is C# and WPF. Most of the code is still in the `Bloxstrap` folder from the fork. Some things to keep in mind:

- Match the style of the code around your change, and keep pull requests to one thing each.
- Anything users see should be plain and short. Write "Couldn't load servers, check your connection" rather than "Error 0x80004005".
- Test your change by running the build. If it touches launching Roblox, launch a game with it.
- Ryven must never inject into the Roblox client or do anything against Roblox's Terms of Use. Pull requests that do will be closed.

## Pull requests

1. Fork the repository and create a branch from `main`.
2. Make your change and fill in the pull request template.
3. A maintainer will review it. We may ask for changes, or decide it doesn't fit Ryven. That's never personal.

By contributing, you agree that your work is released under the repository's [MIT license](../LICENSE).

Everyone taking part is expected to follow the [code of conduct](CODE_OF_CONDUCT.md).
