FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["PaymentApi.Api/PaymentApi.Api.csproj", "PaymentApi.Api/"]
COPY ["PaymentApi.Application/PaymentApi.Application.csproj", "PaymentApi.Application/"]
COPY ["PaymentApi.Domain/PaymentApi.Domain.csproj", "PaymentApi.Domain/"]
COPY ["PaymentApi.Infrastructure/PaymentApi.Infrastructure.csproj", "PaymentApi.Infrastructure/"]
RUN dotnet restore "PaymentApi.Api/PaymentApi.Api.csproj"
COPY . .
WORKDIR "/src/PaymentApi.Api"
RUN dotnet build "./PaymentApi.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./PaymentApi.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "PaymentApi.Api.dll"]
