# syntax=docker/dockerfile:1
# HospitalityOS web apps (task 0.12a: staff). Build context: ./frontend; named context "deploy" = ./deploy (nginx config).
#   docker build -f deploy/web.Dockerfile --build-arg APP=staff --build-context deploy=deploy frontend
# Multi-arch (linux/amd64, linux/arm64; .github/workflows/images.yml): the build output is static files, so the build
# stage always runs on the builder's own platform ($BUILDPLATFORM); only the nginx stage is per architecture.

# ---------- build ----------
FROM --platform=$BUILDPLATFORM node:24-alpine AS build
WORKDIR /src
ENV NX_NO_CLOUD=true NX_DAEMON=false CI=true

COPY package.json package-lock.json ./
RUN --mount=type=cache,id=npm,target=/root/.npm npm ci --no-audit --no-fund

COPY . .
ARG APP=staff
RUN npx nx build ${APP} --configuration=production --output-style=static \
 && cp -r dist/apps/${APP}/browser /out

# ---------- runtime ----------
FROM nginxinc/nginx-unprivileged:1.29-alpine AS runtime
ARG APP=staff
COPY --from=build /out /usr/share/nginx/html
COPY --from=deploy nginx/${APP}.conf /etc/nginx/conf.d/default.conf
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=5s --retries=3 \
    CMD wget -q -O /dev/null http://127.0.0.1:8080/healthz || exit 1
