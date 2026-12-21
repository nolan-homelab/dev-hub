FROM node:22-bookworm-slim AS build
WORKDIR /app

COPY src/Hub.Web/package.json src/Hub.Web/package-lock.json ./
COPY src/Hub.Web/ ./
RUN npm ci && npm run build

FROM nginx:alpine AS final
COPY src/Hub.Web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/Hub.Web/browser /usr/share/nginx/html

EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
