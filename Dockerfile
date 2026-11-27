FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /source
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1

COPY global.json Directory.Build.props Directory.Packages.props NuGet.Config ./
COPY templates/content/shared/MicroWeave.Version.props templates/content/shared/
COPY src/ src/
RUN mkdir -p artifacts/packages \
    && dotnet pack src/MicroWeave.Core/MicroWeave.Core.csproj -c Release -o artifacts/packages \
    && dotnet pack src/MicroWeave.Messaging.MassTransit/MicroWeave.Messaging.MassTransit.csproj -c Release -o artifacts/packages \
    && dotnet pack src/MicroWeave.ServiceDefaults/MicroWeave.ServiceDefaults.csproj -c Release -o artifacts/packages \
    && dotnet pack src/MicroWeave.Gateway/MicroWeave.Gateway.csproj -c Release -o artifacts/packages

COPY samples/ samples/

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID

FROM build AS gateway-publish
RUN dotnet publish samples/Gateway/MicroWeave.Samples.Gateway/MicroWeave.Samples.Gateway.csproj -c Release -o /publish -p:UseAppHost=false

FROM runtime AS gateway
COPY --from=gateway-publish /publish/ ./
ENTRYPOINT ["dotnet", "MicroWeave.Samples.Gateway.dll"]

FROM build AS orders-publish
RUN dotnet publish samples/Services/Orders/MicroWeave.Samples.Orders.Api/MicroWeave.Samples.Orders.Api.csproj -c Release -o /publish -p:UseAppHost=false

FROM runtime AS orders
COPY --from=orders-publish /publish/ ./
ENTRYPOINT ["dotnet", "MicroWeave.Samples.Orders.Api.dll"]

FROM build AS inventory-publish
RUN dotnet publish samples/Services/Inventory/MicroWeave.Samples.Inventory.Api/MicroWeave.Samples.Inventory.Api.csproj -c Release -o /publish -p:UseAppHost=false

FROM runtime AS inventory
COPY --from=inventory-publish /publish/ ./
ENTRYPOINT ["dotnet", "MicroWeave.Samples.Inventory.Api.dll"]

FROM build AS payments-publish
RUN dotnet publish samples/Services/Payments/MicroWeave.Samples.Payments.Api/MicroWeave.Samples.Payments.Api.csproj -c Release -o /publish -p:UseAppHost=false

FROM runtime AS payments
COPY --from=payments-publish /publish/ ./
ENTRYPOINT ["dotnet", "MicroWeave.Samples.Payments.Api.dll"]
