# syntax=docker/dockerfile:1
# Build context: depo kökü (Yardım sayfası ve Word çıktısı kullanim_kilavuzu/ klasörünü okur).
#   docker build -f frontend/Dockerfile .

# Kullanım kılavuzunun Word çıktısı (Markdown -> .docx)
FROM pandoc/core:3.7 AS manual
WORKDIR /src
COPY kullanim_kilavuzu/ kullanim_kilavuzu/
RUN sh kullanim_kilavuzu/araclar/docx.sh /out/Siteteskop-Kullanim-Kilavuzu.docx

FROM node:24-alpine AS build
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY kullanim_kilavuzu/ /src/kullanim_kilavuzu/
COPY frontend/ ./
# VITE_API_URL boş: istekler aynı origin'e (/api) gider ve nginx backend'e yönlendirir.
RUN npm run build

FROM nginx:1.29-alpine AS runtime
COPY frontend/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/frontend/dist /usr/share/nginx/html
COPY --from=manual /out/ /usr/share/nginx/html/kilavuz/
EXPOSE 80
HEALTHCHECK --interval=15s --timeout=3s --retries=5 CMD wget -qO- http://127.0.0.1/healthz || exit 1
