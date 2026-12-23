FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY BaoCaoDACS/BaoCaoDACS.csproj BaoCaoDACS/
RUN dotnet restore BaoCaoDACS/BaoCaoDACS.csproj
COPY BaoCaoDACS/ BaoCaoDACS/
RUN dotnet publish BaoCaoDACS/BaoCaoDACS.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/ ./
RUN mkdir -p wwwroot/images && chown app:app wwwroot/images
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "BaoCaoDACS.dll"]
