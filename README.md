# S1DS-CustomClothing

A paired client/server addon for Schedule I dedicated servers that lets servers author custom clothing textures and sync them to joining clients before the dedicated-server join completes.

## Features

- Paired client and server companion addon built on the S1DS API
- Uses S1DS companion metadata so servers can require the matching client addon
- Registers server-authored clothing variants from `UserData/CustomClothing`
- Serves a manifest and texture payloads through the S1DS server status-query extension point
- Downloads and verifies client-side clothing assets during S1DS join preparation
- Caches downloaded assets under `UserData/DedicatedServerMod/CustomClothingCache`
- Supports per-texture TOML overrides for metadata such as enabled state, display name, description, price, icon, and shop names

## Build

```bash
dotnet build S1DS-CustomClothing.csproj -c Mono_Client
dotnet build S1DS-CustomClothing.csproj -c Mono_Server
```

Build output lands in `bin/<Configuration>/netstandard2.1/`. If deployment paths are configured, the DLL is also copied to the matching `Mods` folder.

## Setup

1. Build or install DedicatedServerMod for both client and server.
2. Copy `local.build.props.example` to `local.build.props`.
3. Set `S1DSApiPath` to the `bin` directory from a built DedicatedServerMod checkout.
4. Set `MonoClientGamePath` and `MonoServerGamePath` to your Schedule I client and dedicated server installs.
5. Build both configurations.
6. Install the client DLL on players that should join servers requiring the addon, and install the server DLL on the dedicated server.
7. Add custom clothing textures under the server's `UserData/CustomClothing` folder using paths that match known S1API clothing asset paths.

When this project is kept next to the `DedicatedServerMod` checkout under the ScheduleOne workspace, it can inherit the root `local.build.props` and default `S1DSApiPath` automatically.

## Notes

- This is a companion addon: the server assembly declares the required client companion metadata.
- The server is authoritative for the custom clothing manifest and asset payloads.
- `local.build.props`, `bin/`, `obj/`, and IDE files are intentionally ignored.
