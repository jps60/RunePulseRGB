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

Start with a clean checkout on main. Update CHANGELOG.md, run the checked build and commit your changes. With Node.js 22.18+ or 24.11+, run the following for a patch release.

~~~sh
npx bumpp@12.3.0 --release patch
git show --stat HEAD
git tag --points-at HEAD
~~~

Review the new version and replace vX.Y.Z with the exact tag before pushing.

~~~sh
git push --atomic origin HEAD:main vX.Y.Z
~~~

For a first release that already has its intended version, use an explicit version instead of patch. Never move a published tag. The version helper checks the manifest, plugin constant, project and assembly versions. Set RELEASE_TAG to the proposed tag to verify it locally.

The Build and publish workflow runs the plugin and packaging checks against public Valheim server references. Branch pushes, pull requests and manual runs with no tag only build and check. A version tag creates a GitHub release and submits the same ZIP to the Valheim community on Thunderstore. The Actions variable THUNDERSTORE_NAMESPACE must be Swiftfingers. Store the team's service account credential in the TCLI_AUTH_TOKEN Actions secret.

If publishing fails, verify the version is absent on Thunderstore before retrying the failed job. To rebuild an existing tag, use the workflow's release_tag input. Once published, make fixes in a new version.

The layout and packaging tools are adapted from [ValheimModTemplate](https://github.com/AugusDogus/ValheimModTemplate). See [the tooling license](../LICENSE.md).
