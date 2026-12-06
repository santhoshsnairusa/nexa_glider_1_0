FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm install
COPY . .
ARG VITE_HELP_ORIGIN=http://localhost:5175
ARG VITE_APP_SERVICE_URL=http://localhost:5080
ARG VITE_MANAGER_UI_URL=http://localhost:5173
ARG VITE_AUTH_UI_URL=http://localhost:5174
ENV VITE_HELP_ORIGIN=$VITE_HELP_ORIGIN
ENV VITE_APP_SERVICE_URL=$VITE_APP_SERVICE_URL
ENV VITE_MANAGER_UI_URL=$VITE_MANAGER_UI_URL
ENV VITE_AUTH_UI_URL=$VITE_AUTH_UI_URL
RUN npm run build

FROM nginx:1.27-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
COPY public/runtime-config.js /usr/share/nginx/html/runtime-config.js
EXPOSE 80
