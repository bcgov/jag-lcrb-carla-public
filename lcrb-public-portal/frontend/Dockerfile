# Builds the Angular SPA and serves it as static files from unprivileged nginx on 8080.

FROM node:24-slim AS build
WORKDIR /app
RUN corepack enable
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
RUN pnpm install --frozen-lockfile
COPY . .
# Path the app is served under, e.g. /lcrb-sandbox/ behind the gov proxy; CI sets it per branch.
ARG BASE_HREF=/
# component-page builds the page for the browser tests; every deployed image uses production.
ARG CONFIGURATION=production
RUN pnpm build --configuration "$CONFIGURATION" --base-href "$BASE_HREF"

FROM nginxinc/nginx-unprivileged:1.29-alpine AS runtime
# The image entrypoint renders templates into conf.d; only BACKEND_URL is substituted.
ENV BACKEND_URL=http://cllc-public-app-gha:8080 \
    NGINX_ENVSUBST_FILTER=BACKEND_URL
COPY nginx/templates/ /etc/nginx/templates/
COPY nginx/security-headers.conf /etc/nginx/security-headers.conf
COPY --from=build /app/dist/lcrb-public-portal-frontend/browser /usr/share/nginx/html
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=5s --retries=3 \
  CMD wget -q -O /dev/null http://127.0.0.1:8080/healthz || exit 1
