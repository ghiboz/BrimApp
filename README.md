# Brim

A bar on the edge of the screen with everyday tools, for Windows 10 and 11: calendar, meetings, weather, clipboard, journal, recorder with local transcripts and summaries, and more.

- **Download**: [Releases](https://github.com/ghiboz/BrimApp/releases)
- **Website**: [brim.ghiboz.com](https://brim.ghiboz.com)
- **Guide**: [Wiki](https://github.com/ghiboz/BrimApp/wiki)

## Plugins

Brim can be extended with plugins: .NET dlls put in a `Plugins` folder, shown at the bottom of the bar.

- [`plugins/Brim.Plugins`](plugins/Brim.Plugins): the interfaces a plugin implements (`IBrimPlugin`) and what Brim gives it (`IPluginHost`).
- [`plugins/samples/Brim.Plugin.Stocks`](plugins/samples/Brim.Plugin.Stocks): a complete sample, a few stocks with price and change of the day.
- [Writing a plugin](https://github.com/ghiboz/BrimApp/wiki/Writing-a-plugin): the guide.

Open `plugins/BrimPlugins.sln` and build: in Debug the sample copies itself to `%LOCALAPPDATA%\Brim\Plugins`, and Brim asks to turn it on the next time it starts.
