FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Chép riêng các tệp project trước để tận dụng cache khi restore.
COPY src/PetSpa.Api/PetSpa.Api.csproj src/PetSpa.Api/
COPY src/PetSpa.SharedKernel/PetSpa.SharedKernel.csproj src/PetSpa.SharedKernel/
COPY src/PetSpa.Modules/Auth/PetSpa.Modules.Auth.csproj src/PetSpa.Modules/Auth/
COPY src/PetSpa.Modules/Billing/PetSpa.Modules.Billing.csproj src/PetSpa.Modules/Billing/
COPY src/PetSpa.Modules/Booking/PetSpa.Modules.Booking.csproj src/PetSpa.Modules/Booking/
COPY src/PetSpa.Modules/Customer/PetSpa.Modules.Customer.csproj src/PetSpa.Modules/Customer/
COPY src/PetSpa.Modules/Operation/PetSpa.Modules.Operation.csproj src/PetSpa.Modules/Operation/
COPY src/PetSpa.Modules/Resource/PetSpa.Modules.Resource.csproj src/PetSpa.Modules/Resource/
RUN dotnet restore src/PetSpa.Api/PetSpa.Api.csproj
COPY src/ src/
RUN dotnet publish src/PetSpa.Api/PetSpa.Api.csproj -c Release -o /app/publish --no-restore

# Container chạy một lần để áp dụng migration của sáu module.
FROM build AS migrate
RUN dotnet tool install --tool-path /tools dotnet-ef --version 10.0.13
RUN dotnet build src/PetSpa.Api/PetSpa.Api.csproj --no-restore
CMD ["sh", "-c", "set -e; for m in Auth Billing Booking Customer Operation Resource; do /tools/dotnet-ef database update --no-build --project src/PetSpa.Modules/$m/PetSpa.Modules.$m.csproj --startup-project src/PetSpa.Api/PetSpa.Api.csproj --context ${m}DbContext; done"]

# Image chạy API. Giữ ở cuối để `docker build .` tạo đúng image này.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
# Thư mục khóa Data Protection phải thuộc user app để volume ghi được.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R $APP_UID /home/app/.aspnet
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "PetSpa.Api.dll"]
