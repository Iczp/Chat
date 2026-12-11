# 请参阅 https://aka.ms/customizecontainer 以了解如何自定义调试容器，以及 Visual Studio 如何使用此 Dockerfile 生成映像以更快地进行调试。

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
RUN apt-get update \
    && apt-get install -y --no-install-recommends clang zlib1g-dev \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /src
COPY ["NuGet.Config", "."]
COPY ["common.props", "."]
COPY ["IczpNet.jpg", "."]
COPY ["README.md", "."]
COPY ["host/IczpNet.Chat.HttpApi.Host/IczpNet.Chat.HttpApi.Host.csproj", "host/IczpNet.Chat.HttpApi.Host/"]
COPY ["integration/IczpNet.Chat.AppDevice/IczpNet.Chat.AppDevice.csproj", "integration/IczpNet.Chat.AppDevice/"]
COPY ["src/IczpNet.Chat.Application/IczpNet.Chat.Application.csproj", "src/IczpNet.Chat.Application/"]
COPY ["src/IczpNet.Chat.Application.Contracts/IczpNet.Chat.Application.Contracts.csproj", "src/IczpNet.Chat.Application.Contracts/"]
COPY ["src/IczpNet.Chat.Admin.Application/IczpNet.Chat.Admin.Application.csproj", "src/IczpNet.Chat.Admin.Application/"]
COPY ["src/IczpNet.Chat.Admin.Application.Contracts/IczpNet.Chat.Admin.Application.Contracts.csproj", "src/IczpNet.Chat.Admin.Application.Contracts/"]
COPY ["src/IczpNet.Chat.Domain.Shared/IczpNet.Chat.Domain.Shared.csproj", "src/IczpNet.Chat.Domain.Shared/"]
COPY ["src/IczpNet.Chat.Domain/IczpNet.Chat.Domain.csproj", "src/IczpNet.Chat.Domain/"]
COPY ["src/IczpNet.Chat.HttpApi/IczpNet.Chat.HttpApi.csproj", "src/IczpNet.Chat.HttpApi/"]
COPY ["src/IczpNet.Chat.EntityFrameworkCore/IczpNet.Chat.EntityFrameworkCore.csproj", "src/IczpNet.Chat.EntityFrameworkCore/"]
COPY ["src/IczpNet.Chat.LicenseNative/IczpNet.Chat.LicenseNative.csproj", "src/IczpNet.Chat.LicenseNative/"]
COPY ["tools/IczpNet.LicenseGenerator/IczpNet.LicenseGenerator.csproj", "tools/IczpNet.LicenseGenerator/"]
COPY ["host/IczpNet.Chat.Host.Shared/IczpNet.Chat.Host.Shared.csproj", "host/IczpNet.Chat.Host.Shared/"]
RUN dotnet restore "./host/IczpNet.Chat.HttpApi.Host/IczpNet.Chat.HttpApi.Host.csproj" \
    && dotnet restore "./src/IczpNet.Chat.LicenseNative/IczpNet.Chat.LicenseNative.csproj" -r linux-x64 \
    && dotnet restore "./tools/IczpNet.LicenseGenerator/IczpNet.LicenseGenerator.csproj"
COPY . .
WORKDIR "/src/host/IczpNet.Chat.HttpApi.Host"
RUN dotnet build "./IczpNet.Chat.HttpApi.Host.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./IczpNet.Chat.HttpApi.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false /p:DebugType=None /p:DebugSymbols=false \
    && rm -f /app/publish/*.pdb \
    && dotnet run --project "/src/tools/IczpNet.LicenseGenerator/IczpNet.LicenseGenerator.csproj" -c $BUILD_CONFIGURATION -- \
        seal --publish-dir /app/publish --out-file "/src/src/IczpNet.Chat.LicenseNative/IntegrityHashes.g.cs" \
    && dotnet publish "/src/src/IczpNet.Chat.LicenseNative/IczpNet.Chat.LicenseNative.csproj" -c Release -r linux-x64 \
        /p:PublishAot=true /p:NativeLib=Shared -o /app/native \
    && cp /app/native/iczp_license.so /app/publish/libiczp_license.so

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "IczpNet.Chat.HttpApi.Host.dll"]
