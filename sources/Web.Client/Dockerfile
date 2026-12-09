# Darts-IQ Web-Client – Build-Kontext: sources/Web.Client
# docker build -t darts-iq-web sources/Web.Client

FROM node:22-alpine AS build
WORKDIR /app

# Lockfile von pnpm oder npm – je nachdem, was im Repo liegt.
COPY package.json pnpm-lock.yaml* package-lock.json* ./
RUN if [ -f pnpm-lock.yaml ]; then corepack enable && pnpm install --frozen-lockfile; \
    else npm ci; fi

COPY . .
RUN if [ -f pnpm-lock.yaml ]; then pnpm build; else npm run build; fi

FROM nginx:1.27-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
