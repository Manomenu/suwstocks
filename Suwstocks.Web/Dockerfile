FROM docker.io/library/node:26.3-alpine3.22 AS builder
ENV COREPACK_ENABLE_DOWNLOAD_PROMPT=0
WORKDIR /app
COPY Suwstocks.Web/package.json Suwstocks.Web/pnpm-lock.yaml Suwstocks.Web/pnpm-workspace.yaml ./
RUN npm install -g corepack@0.36.0 && corepack enable && pnpm install --frozen-lockfile
COPY Suwstocks.Web/ ./
RUN pnpm exec vite build

FROM docker.io/nginxinc/nginx-unprivileged:1.31.7-alpine
ENV NGINX_ENVSUBST_FILTER="^(API_UPSTREAM|NGINX_LOCAL_RESOLVERS)$"
ENV NGINX_ENTRYPOINT_LOCAL_RESOLVERS=1
ENV API_UPSTREAM="http://server:6370"
COPY --from=builder /app/dist /usr/share/nginx/html
COPY Suwstocks.Web/nginx.conf.template /etc/nginx/templates/default.conf.template
EXPOSE 8080
