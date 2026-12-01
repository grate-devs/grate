# Build toolchain only; released files remain standalone NativeAOT ZIPs.
FROM mcr.microsoft.com/dotnet/sdk:11.0.100-alpine3.24@sha256:52556c0fb9d0f609ae9aeab9efeeba96f4acc2f7038f7696f2235ccbdbb8e290
RUN apk add --no-cache clang
