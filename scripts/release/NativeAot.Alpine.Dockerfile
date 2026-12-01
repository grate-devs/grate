# Build toolchain only; released files remain standalone NativeAOT ZIPs.
FROM mcr.microsoft.com/dotnet/sdk:11.0.100-alpine3.24@sha256:52556c0fb9d0f609ae9aeab9efeeba96f4acc2f7038f7696f2235ccbdbb8e290
# build-base supplies binutils (objcopy) for the .NET symbol-stripping step.
RUN apk add --no-cache clang build-base
