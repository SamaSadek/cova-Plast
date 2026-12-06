FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/Store.Web/Store.Web.csproj src/Store.Web/
RUN dotnet restore src/Store.Web/Store.Web.csproj
COPY src/Store.Web/ src/Store.Web/
RUN dotnet publish src/Store.Web/Store.Web.csproj -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /publish .
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys /home/app/product-photos \
    && chown -R app:app /home/app/.aspnet /home/app/product-photos
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Store.Web.dll"]
