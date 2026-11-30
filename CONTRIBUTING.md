# Contributing

I'm very happy that you are reading this page! Grate needs all the contributors it can get!
I'll try to jot down a few notes on how to get started developing grate.

For maintainers, the [release process](docs/ReleaseProcess.md) covers preparation,
publication, verification, and recovery. The repository's
[release-grate skill](.agents/skills/release-grate/SKILL.md) supports the same work.

## Get .NET 11

Install the stable SDK pinned in `global.json`: .NET `11.0.100`.
It is available from the [.NET 11 downloads](https://dotnet.microsoft.com/download/dotnet/11.0).
Grate targets .NET 8/9/10/11; install the .NET 8, 9 and 10 runtimes as well to
execute tests for those target frameworks. See
[package release guidance](docs/Packaging.md) for all distribution formats and
the bundled runtime requirements.

CI installs the stable SDK selected by `global.json`. Docker uses pinned .NET 11
GA SDK and runtime-deps images on Alpine 3.24. Update the SDK/runtime pins and
both image tags/digests together for servicing releases; rebuild all self-contained outputs
to pick up runtime security fixes. Existing .NET 8/9/10 runtime minimum checks
and the patched native SQLite dependency remain in effect.
Self-contained .NET 8/9/10 distributions use the selected SDK's latest runtime patch and reject versions below
8.0.33 / 9.0.22 / 10.0.14. These are security minimums, not exact runtime pins.
Self-contained .NET 11 distributions use the exact `RuntimeFrameworkVersion` in
`Directory.Build.props`, currently `11.0.0`; update that pin when servicing the runtime.
Also update `RUNTIME_VERSION` in `installers/docker/Dockerfile`: Docker passes
that argument to `dotnet publish`, overriding `RuntimeFrameworkVersion` for the image.
Pull fresh base images when rebuilding Docker (`docker buildx build --pull ...`), record the resulting
image digests, and verify the embedded runtime and native SQLite versions before releasing.
The Docker final stage supplies Alpine and ICU; the .NET runtime is embedded by `dotnet publish` in the build stage.
MSI and Debian recipes consume those published standalone binaries; framework-dependent tools and libraries use the consumer's runtime.

Publishing and packing collect original dependency licenses and notices through
the SDK's MSBuild runtime. Keep `THIRD-PARTY-NOTICES.txt` with redistributed binaries;
see [dependency licensing](docs/DependencyLicenses.md) for the inventory,
source-text update workflow and unresolved restricted-component obligations.

### Working with the stable .NET 10 SDK

To work only on the `net10.0` target without installing the .NET 11 SDK,
run from a directory outside the checkout so the repository's `global.json`
does not select the .NET 11 SDK. With a stable .NET 10 SDK selected by
`dotnet --version`, use absolute paths and override the target list, for example:

```sh
dotnet build /absolute/path/to/grate/unittests/Basic_tests/Basic_tests.csproj -c Release -p:TargetFrameworks=net10.0
dotnet /absolute/path/to/grate/unittests/Basic_tests/bin/Release/net10.0/Basic_tests.dll --filter-class Basic_tests.CommandLineParsing.CliInvocationTests --minimum-expected-tests 1
```

The second command runs the test executable directly because the repository's
`global.json` also selects the test runner. This workflow covers `net10.0` only;
building and testing `net11.0` still requires the pinned SDK.

### Solution and package configuration

Open `grate.slnx` in your IDE or use `dotnet build grate.slnx`. The XML solution
uses the same projects and build configurations as the former `.sln` file.
The `CoreTests.slnf` and `UnitTests.slnf` filters select subsets of this solution.
SLNX requires .NET SDK 9.0.200 or newer; the pinned SDK and stable .NET 10 fallback
both support it.

Define package versions in `Directory.Packages.props` and add versionless
`PackageReference` entries to projects. Central transitive pinning remains enabled:
centrally listed versions also constrain transitive dependencies, and pinned
dependencies can become explicit dependencies of packed libraries. Per-project
`VersionOverride` entries are disabled so package updates have one source of truth.
See [Central Package Management](https://learn.microsoft.com/nuget/consume-packages/central-package-management).

`NuGet.Config` selects nuget.org for packages and vulnerability data, including in
Docker builds. `Directory.Build.props` enables audit of direct and transitive
dependencies at every severity and package pruning, including when building only
`net8.0` or `net9.0`. Pruning removes packages already supplied by the target
framework. Audit warnings fail the build through the existing warnings-as-errors
policy; fix the dependency rather than disabling audit.
See [NuGet Audit](https://learn.microsoft.com/nuget/concepts/auditing-packages)
and [package pruning](https://learn.microsoft.com/nuget/consume-packages/package-references-in-project-files#pruning-packagereference-dependencies).

## Get (buy, borrow, rent, or whatever) a computer with an operating system on it

.NET 8+ runs on Windows, macOS or Linux. You choose what you like to use for development.

## Get Docker

Grate uses docker extensively for testing against different databases, so you need to get it from e.g. 
[The docker website](https://www.docker.com/products/docker-desktop), or you can probably use a package manager on your platform to 
install it.

## Clone the grate repo

```
git clone https://github.com/grate-devs/grate.git
```

## Run the tests, to make sure you are properly up and running

```
> cd grate
> dotnet test --solution "$PWD/unittests/CoreTests.slnf" --framework net11.0 --max-parallel-test-modules 1
```

This runs the same seven core/database test projects as CI. Run one module at a
time on a development machine: database containers share Docker Desktop's memory,
and running several SQL Server or Oracle instances together can exhaust it.
Each CI database job has a separate runner. Omit `--framework net11.0` to test all
four supported frameworks, provided their runtimes are installed.

Running `dotnet test` from the repository root includes 17 test projects across
four frameworks, including command-line and Docker integration tests. MTP can run
as many modules concurrently as there are logical processors. The existing
`unittests/UnitTests.slnf` also includes these integration projects.

Local Docker integration tests automatically build `grate-local:tests` from your
checkout immediately before the first migration that needs the application
container. Building projects, listing tests, or filtering out these tests does
not run `docker build`. The selected Docker projects and target frameworks share
one image build per normal .NET build; Docker reuses cached layers when inputs
are unchanged. No image is pushed.

A fully cached build can retain the image's original creation timestamp. Test
helpers run on the host and are not included in the application image.

```sh
dotnet test --framework net11.0 --max-parallel-test-modules 1
```

CI and an explicit image other than `grate-local:tests` do not trigger this
build. Set `GrateBuildLocalDockerImage=false` to disable it explicitly.

The Docker test projects copy `unittests/Docker/testconfig.local.json` beside their
executables as MTP configuration. It sets
`GrateTestConfig__DefaultApplicationDockerImage=grate-local:tests`. An explicit
`GrateTestConfig__ApplicationDockerImage` takes precedence, so callers can still
select another image without editing the profile. Local runs need neither
variable on the command line.

Builds with `CI=true` or `ContinuousIntegrationBuild=true` select the separate
`testconfig.ci.json`, which does not set a local image. `GrateTestEnvironment`
can explicitly select `local` or `ci` during a build. `--no-build` uses whichever
configuration was copied by the preceding build.

The application-image setting applies only to Docker integration tests.
`GrateTestConfig__DockerImage` independently selects the database image. The CI
integration workflow currently disables the Docker tests because it does not
build and pass a matching application image to them.

For a focused Docker check, add, for example,
`--project "$PWD/unittests/Docker/Docker.Sqlite/Docker.Sqlite.csproj"`.

`--no-build`, `--test-modules`, and direct test-executable runs reuse the last
build plan. If it has already built the image, they do not rebuild it. Run without
`--no-build` after changing application sources to prepare a fresh build plan.
When automatic image building is disabled, prepare it explicitly:

```sh
docker build -f installers/docker/Dockerfile -t grate-local:tests .
```

### Azure SQL Database preview on Apple Silicon

From the repository root, use Docker Desktop with Linux containers on an Apple
Silicon Mac running macOS 14 or later. Microsoft specifies at least 2 CPU cores,
4 GB of memory for the runtime VM and 10 GB of free disk space.
[Microsoft's container prerequisites](https://microsoft.github.io/azure-sql-dev-hub/container/get-started.html#prerequisites)

Run this single provider test with the ARM64 manifest pinned by digest. The shell
variables apply only to this command. Leave `GrateTestConfig__AdminConnectionString`
unset so the fixture creates a disposable container.

```sh
DOCKER_HOST="$(docker context inspect desktop-linux --format '{{.Endpoints.docker.Host}}')" \
GrateTestConfig__DockerImage=mcr.microsoft.com/mssql/azure-sql-db-server@sha256:d4796c7740b15d39426c792d746b276d987faeb35b344365acadc2bb077cd9da \
dotnet test --project unittests/SqlServer --framework net11.0 \
  --filter-class SqlServer.Fixture.AzureSqlDatabase --explicit only --minimum-expected-tests 1
```

The fixture waits for a SQL query against `master`. The test checks the host
and container architectures, creates a fresh database through grate and verifies
Azure SQL Database engine edition 5. It checks the migrated table, row and script
history after each of two runs. The normal SQL Server suite keeps its SQL Server
2022 image and server collation tests. Azure SQL Database requires a separate
connection to change databases, and this preview omits backup and restore.
[Microsoft's preview FAQ](https://microsoft.github.io/azure-sql-dev-hub/container/faq.html)

## CI scheduling

PR CI starts with the shared validation preflight. On success the build,
Linux/Windows isolated tests and compatibility workflow can start. The database
matrix, CodeQL analysis, NuGet/tool validation, standalone packages and Alpine
checks also wait for the build and isolated tests. Superseded PR runs are
cancelled by workflow concurrency.

`CI result` requires all verification phases, including the compatibility
producers and the `PR validation` inventory check. A failed, cancelled, missing
or unexpectedly skipped required phase fails the aggregate. Both HTML reports
collect their own test artifacts and can finish after the gate.
This phase summary complements the `PR validation` matrix-inventory check added
in #913. Its main-protection ruleset remains a separate proposal; workflow changes
do not themselves configure repository branch protection.

Run scheduling/gate regressions locally with
`pwsh -NoProfile -File scripts/Test-CiPolicy.Tests.ps1` and validate workflow syntax
with `actionlint .github/workflows/ci.yml`. Separate integration and
release-artifact workflows retain their own triggers and trust boundaries.

## Build a self-contained executable (if you want)

Grate is set up to build in the whole .NET framework in the executable when built in release mode, so the executable is a bit bigger than you 
might expect. But it's totally independent of .NET being installed on the runtime environment at all, and not of the versions actually installed either.
You can build a self-contained executable just using `dotnet publish` (example from my mac below)

```
> cd src/grate
> dotnet publish -r osx-x64 --self-contained true --framework net11.0 -c Release -o /tmp/grate
```

Find the fully independent executable, and the noticable size:
```
> ls -lh /tmp/grate 
total 59808
-rwxr-xr-x  1 erik  staff    29M Sep 14 23:22 grate
```

Verify that the executable is working:
```
> /tmp/grate/grate 
Option '--connectionstring' is required.

Description:
  The new grate - sql for the 20s

Usage:
  grate [options]

Options:
  --database <database>                                                    OBSOLETE: Please specify the connection string instead
  -c, -cs, --connectionstring, --connstring <connectionstring> (REQUIRED)  You now provide an entire connection string. ServerName and Database are obsolete.
  -f, --files, --sqlfilesdirectory <sqlfilesdirectory>                     The directory where your SQL scripts are [default: .]
  -o, --output, --outputPath <outputPath>                                  Directory for migration artifacts such as copies of executed SQL scripts.
                                                                           To save console logs, redirect stdout and stderr. [default:
                                                                           /Users/erik/.local/share/grate]
  -s, --instance, --server, --servername <servername>                      OBSOLETE: Please specify the connection string instead.
  -a, -acs, -csa, --adminconnectionstring, --adminconnstring               The connection string for connecting to master, if you want to create the database.
  <adminconnectionstring>
  --accesstoken <accesstoken>                                              Access token to be used for logging in to SQL Server / Azure SQL Database.
  -ct, --commandtimeout <commandtimeout>                                   This is the timeout when commands are run. This is not for admin commands or 
                                                                           restore. [default: 60]
  -cta, --admincommandtimeout <admincommandtimeout>                        This is the timeout when administration commands are run (except for restore, which 
                                                                           has its own). [default: 300]
  --databasetype, --dbt, --dt <mariadb|oracle|postgresql|sqlserver>        Tells grate what type of database it is running on. [default: sqlserver]
  --schemaversion <schemaversion>                                          Specify the version directly.
  -t, --transaction, --trx <transaction>                                   Run the migration in a transaction
  --env, --environment <environment>                                       Run for only a certain environment (can be specified multiple times to run for more 
                                                                           environments)
  --sc, --schema, --schemaname <schemaname>                                The schema to use for the migration tables [default: grate]
  -ni, --noninteractive, --silent                                          Silent - tells grate not to ask for any input when it runs.
  -v, --verbose                                                            Verbose output
  --version                                                                Show version information
  -?, -h, --help                                                           Show help and usage information
```

## Open your favourite editor or IDE, and start hacking

I really like [Jetbrains Rider](https://www.jetbrains.com/rider/), but it does cost money. Free alternatives are e.g. [Visual Studio Code](https://code.visualstudio.com/download)
(free, and cross platform), or [Visual Studio Community Edition](https://visualstudio.microsoft.com/downloads/). Use what you love, and start hacking :)
