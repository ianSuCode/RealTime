FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY RealTime.NetCore.Server/ RealTime.NetCore.Server/
RUN dotnet publish RealTime.NetCore.Server -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
COPY RealTime.Web/ /web/
ENV WebRoot=/web
EXPOSE 5050
ENTRYPOINT ["dotnet", "RealTime.NetCore.Server.dll", "--urls", "http://0.0.0.0:5050"]
