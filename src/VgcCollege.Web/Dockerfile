# Build from the repository root: docker build -f src/VgcCollege.Web/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/VgcCollege.Web/VgcCollege.Web.csproj src/VgcCollege.Web/
RUN dotnet restore src/VgcCollege.Web
COPY src/VgcCollege.Web src/VgcCollege.Web
RUN dotnet publish src/VgcCollege.Web -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The database lives in a folder the non-root user can write to
RUN mkdir /data && chown $APP_UID /data
VOLUME /data
ENV ConnectionStrings__DefaultConnection="Data Source=/data/vgccollege.db"
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "VgcCollege.Web.dll"]
