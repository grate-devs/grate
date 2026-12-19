FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0.101-alpine3.24@sha256:92a0af16d2c12d44bcbac29e985153764654e7242a42f3627cb5e03aa0a71a73 AS build

ARG TARGETARCH
ARG TARGETFRAMEWORK=net11.0
ARG RUNTIME_VERSION=11.0.1
ARG RUNTIME
ARG VERSION=1.0.0
ARG GRATE_DISTRIBUTION=All
WORKDIR /app
COPY global.json NuGet.Config *.props ./
COPY *.targets LICENSE ./
COPY *.ruleset ./
COPY scripts/licenses/ ./scripts/licenses/
COPY src/ ./src/
COPY docs/skills/use-grate/ ./docs/skills/use-grate/
RUN if [ -z "$RUNTIME" ]; then \
      case "$TARGETARCH" in \
        amd64) RUNTIME=linux-musl-x64 ;; \
        arm64) RUNTIME=linux-musl-arm64 ;; \
        *) echo "Unsupported target architecture: $TARGETARCH" >&2; exit 1 ;; \
      esac; \
    fi; \
    dotnet publish --framework "$TARGETFRAMEWORK" --runtime "$RUNTIME" ./src/grate/grate.csproj \
    -c release --self-contained -p:SelfContained=true -p:TargetFrameworks="$TARGETFRAMEWORK" \
    -p:RuntimeFrameworkVersion="$RUNTIME_VERSION" -p:GrateDistribution="$GRATE_DISTRIBUTION" \
    /p:Version="$VERSION" /p:RuntimeIdentifiers="" \
    -o /publish

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0.1-alpine3.24@sha256:2e83f615eba9c3f3cdb95d0ea6599ac427589c9cdb1eeb79132954b2dca9a18f AS runtime
RUN apk add --no-cache icu-libs
WORKDIR /app

COPY --chmod=0755 --from=build /publish .
COPY --chmod=0755 installers/docker/entrypoint.sh .
RUN mkdir /output
# Add globalization support to the OS so .Net can use cultures
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

# Expand environment variables into the response file, then run grate
ENTRYPOINT ["./entrypoint.sh"]
