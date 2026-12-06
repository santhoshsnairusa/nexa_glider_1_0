FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
ARG VITE_API_BASE_URL=http://localhost:5080
ARG VITE_NEXA_HELP_URL=http://localhost:5175
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL
ENV VITE_NEXA_HELP_URL=$VITE_NEXA_HELP_URL
RUN npm run build

FROM nginx:1.27-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
