FROM nginx:alpine
COPY src/ConexaoSolidaria.Web/nginx.conf /etc/nginx/conf.d/default.conf
COPY src/ConexaoSolidaria.Web/index.html /usr/share/nginx/html/index.html
COPY src/ConexaoSolidaria.Web/styles.css /usr/share/nginx/html/styles.css
COPY src/ConexaoSolidaria.Web/app.js /usr/share/nginx/html/app.js
EXPOSE 80
