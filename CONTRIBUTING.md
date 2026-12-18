# Contributing

Thanks for helping to make NETworkManager better! There are several ways to contribute:

- **Bugs and feature requests:** search the [existing issues](https://github.com/BornToBeRoot/NETworkManager/issues) first, then create a [new issue](https://github.com/BornToBeRoot/NETworkManager/issues/new/choose) with the matching template.
- **Questions and ideas:** use the [GitHub discussions](https://github.com/BornToBeRoot/NETworkManager/discussions).
- **Security vulnerabilities:** please don't open a public issue, see the [security policy](SECURITY.md).
- **Code, documentation and translations:** see the sections below.

Everyone who contributes code, documentation or translations can add their name to the [contributors](CONTRIBUTORS.md) list with a pull request. Please follow the [code of conduct](CODE_OF_CONDUCT.md).

## Code

**Before you start**

- Comment on the issue (or create one) to let me know that you are working on it, especially before larger changes. This avoids duplicate work and lets us agree on the approach first.
- NETworkManager is a WPF application and only builds and runs on **Windows**. You need:
  - [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (the version is pinned in `Source/global.json`)
  - [Visual Studio 2026](https://visualstudio.microsoft.com/) with the workloads `.NET desktop development` and `Universal Windows Platform development`, or [JetBrains Rider](https://www.jetbrains.com/rider/) (the UWP workload still has to be installed via the Visual Studio Installer)

**Make your change**

1. Fork the repository and create a branch from `main`.
2. Keep a pull request focused on one fix or feature, and follow the patterns of the existing code (MVVM, [`.editorconfig`](Source/.editorconfig), the [UI and code conventions](.claude/skills/feature-review/references/conventions.md)).
3. Build and test on Windows:

   ```powershell
   dotnet build .\Source\NETworkManager.sln
   dotnet test --project .\Source\NETworkManager.Tests
   ```

   For UI changes, check the light and the dark theme.
4. Add new texts only to `Source/NETworkManager.Core/Localization/Resources/Strings.resx` (and, in alphabetical order, to `Strings.Designer.cs`). Don't edit the translated `Strings.*.resx` files, they are synchronized from Transifex.
5. Update the [documentation](Website/docs) if needed and add an entry to the [changelog](Website/docs/changelog/next-release.md).
6. Send a [pull request](https://github.com/BornToBeRoot/NETworkManager/pulls) and fill out the template.

Contributions are licensed under the [GNU General Public License v3.0](LICENSE).

## Documentation

- The documentation is based on [Docusaurus](https://docusaurus.io/), hosted on GitHub Pages and published at [borntoberoot.net/NETworkManager](https://borntoberoot.net/NETworkManager/).
- Small changes: click **Edit this page** at the bottom of a documentation page.
- Larger changes: fork the repository and change the files in the `Website` folder. To preview them, install [Node.js](https://nodejs.org/) (LTS) and run:

  ```powershell
  cd Website
  yarn install
  yarn start
  ```

## Translation

- The translations are managed on [Transifex](https://app.transifex.com/BornToBeRoot/NETworkManager/dashboard/), not in the repository.
- To translate or review a language, create a Transifex account and join the language team.
- A new language can be requested on Transifex (or with a [new issue](https://github.com/BornToBeRoot/NETworkManager/issues/new/choose)).
