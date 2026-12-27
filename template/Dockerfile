FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY artifacts/publish/ ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ServiceSeed.Api.dll"]
