# Developing RunePulseRGB

The plugin lives in src/RunePulseRGB. Open RunePulseRGB.sln to work on it and the .NET checks together. The plugin targets .NET Standard 2.1. Use .NET SDK 8.0.400 or a later .NET 8 SDK and Bun 1.4.1 or newer. Bun is only needed for release tooling.

## Local references

Install Valheim and BepInEx 5. The build looks for standard Windows and Linux Steam paths. It prefers the Windows r2modman Default profile when available, then falls back to the game directory. For other locations, create an ignored Environment.props in the repository root.

~~~xml
<Project>
  <PropertyGroup>
    <GameDir>/path/to/Valheim</GameDir>
    <BepInExDir>/path/to/profile/BepInEx</BepInExDir>
  </PropertyGroup>
</Project>
~~~

You can also pass -p:GameDir=... and -p:BepInExDir=... to dotnet build. Override ManagedDir to point directly at a Managed directory, including dedicated server references. RunePulseRGB runs on clients only.

## Build and verify

PowerShell users can run ./build.ps1 from the repository root. Use -Dotnet and -Bun for executable paths outside PATH. The script installs locked tool dependencies, runs both test suites, builds a checked ZIP in artifacts/ and copies it to dist/ for existing scripts. The equivalent cross-platform commands are

~~~sh
bun install --frozen-lockfile
bun run typecheck
bun test tests/
dotnet run --project tests/Checks.csproj -c Release
dotnet build src/RunePulseRGB/RunePulseRGB.csproj -c Release -t:Package
bun run scripts/validate-package.ts
~~~

For a plugin-only build, omit -t:Package. The standard checks use loopback servers and temporary files. Windows enumerates HID devices without changing lighting. To test a physical lamp with Valheim closed, run the following command. It sends one second of blue and then green.

~~~sh
dotnet run --project tests/Checks.csproj -c Release -- --check-usb-release
~~~

## Prepare a version

Run bun scripts/release-version.mjs MAJOR.MINOR.PATCH with the actual next version. This checks the previous version before editing the manifest, project, PluginVersion and assembly attributes. Update CHANGELOG.md and review the diff, then run the checked build. Set RELEASE_TAG to vMAJOR.MINOR.PATCH to verify a proposed tag.

The GitHub Actions workflow builds against public dedicated server references, runs the checks and uploads the validated ZIP as a workflow artifact. It has read-only repository permissions. Neither build path installs the mod, tags commits or publishes releases.

The layout and packaging tools are adapted from [ValheimModTemplate](https://github.com/AugusDogus/ValheimModTemplate). See [the tooling license](../LICENSE.md).
