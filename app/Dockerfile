FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG RUNTIME_ID=linux-x64
WORKDIR /src
RUN apt-get update && apt-get install -y --no-install-recommends clang zlib1g-dev \
    && rm -rf /var/lib/apt/lists/*
COPY DepreciacionApp.csproj packages.lock.json ./
RUN dotnet restore DepreciacionApp.csproj -r ${RUNTIME_ID}
COPY . .
RUN dotnet publish DepreciacionApp.csproj -c Release -r ${RUNTIME_ID} --self-contained true --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends \
    libx11-6 libice6 libsm6 libfontconfig1 libgl1 libglib2.0-0 \
    libxrandr2 libxi6 libxcursor1 libxrender1 fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir /data && chown app:app /data
ENV DEPRECIACION_DATA_DIR=/data
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["./DepreciacionApp"]
