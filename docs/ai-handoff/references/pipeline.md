# NuGet Pipeline

## Current Shape

Pipeline path:

```text
pipelines/nuget.yaml
```

It is manual only:

```yaml
trigger: none
pr: none
```

It uses:

- .NET SDK `10.x`
- Azure Artifacts feed variable `VstsFeed`
- version pattern `0.<minorVersion>.<Build.BuildId>`
- package output variable `PackageOutputPath: '$(Build.ArtifactStagingDirectory)/nupkgs'`

## Manual Runs

The boolean `publishPackages` parameter defaults to `false`. A default run builds, tests, packs, and uploads the `nupkgs` build artifact. The pipeline includes the Azure Artifacts push step only when `publishPackages` is explicitly set to `true`. Confirm the intended package version against the versions already in the destination feed before enabling push for a release run.

The build artifact is uploaded before the optional feed push, so the packaged output remains available for inspection if the push fails.

## Projects Packed

The pipeline packs five projects:

- `DomainProject`
- `ApplicationProject`
- `InfrastructureProject`
- `InfrastructureMediatRProject`
- `InfrastructureHttpEventsProject`

Each `pack` step sets the same output directory.

```yaml
packDirectory: '$(PackageOutputPath)'
```

The optional `push` step reads the packages from that directory.

```yaml
searchPatternPush: '$(PackageOutputPath)/*.nupkg'
```

The artifact publication step and package diagnostics use the same directory. The pack steps write symbols as `.snupkg` files alongside the `.nupkg` files.

## Build Step

The pipeline build uses:

```yaml
dotnet build -c $(BuildConfiguration) --no-restore -p:GeneratePackageOnBuild=false
```

This prevents `GeneratePackageOnBuild=True` in project files from producing extra packages before the explicit pack steps.

## If Editing Pipeline

Keep these invariants:

- build should not generate packages;
- pack should be the only package creation step;
- artifact publication should publish `$(PackageOutputPath)` before any feed push;
- push should publish exactly from `$(PackageOutputPath)`;
- the pipeline should include push only when `publishPackages` is `true`.
