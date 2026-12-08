FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json* ./
RUN npm ci
COPY . .
ARG VITE_API_URL
ARG VITE_SITE_BASENAME=/
ARG VITE_WEBSITE_NAME=Viralt
ARG VITE_PROJECT_NAME=Viralt
ENV VITE_API_URL=$VITE_API_URL VITE_SITE_BASENAME=$VITE_SITE_BASENAME \
    VITE_WEBSITE_NAME=$VITE_WEBSITE_NAME VITE_PROJECT_NAME=$VITE_PROJECT_NAME
RUN npm run build

# nginx não root (usuário nginx, UID 101), ouvindo na porta 8080 (ver nginx.conf).
FROM nginxinc/nginx-unprivileged:alpine AS final
COPY --from=build /app/build /usr/share/nginx/html
# nginx.conf é template: o entrypoint gera conf.d/default.conf com o resolver do resolv.conf.
COPY nginx.conf /etc/nginx/templates/default.conf.template
ENV NGINX_ENTRYPOINT_LOCAL_RESOLVERS=1
EXPOSE 8080
USER 101
CMD ["nginx", "-g", "daemon off;"]
