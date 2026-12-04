# Учёт складских товаров — API в Docker

Учебный API-сервис для проекта учёта складских товаров. Кладовщик может получить список товаров и проверить доступность сервиса.

## Технологии
- .NET 8 Minimal API
- Docker
- HTTP/JSON

## Endpoints

| Метод | Путь | Назначение |
|---|---|---|
| GET | `/health` | Проверка состояния API |
| GET | `/products` | Получение списка товаров |
| GET | `/` | Информация о сервисе |

## Запуск без Docker

Требуется установленный .NET 8 SDK.

```bash
dotnet restore
dotnet run --urls http://localhost:8080
```

Проверка в другом терминале:

```bash
curl http://localhost:8080/health
curl http://localhost:8080/products
```

## Сборка и запуск Docker

Из каталога, где находится Dockerfile:

```bash
docker build -t warehouse-inventory-api .
docker run -d --name warehouse-api -p 8080:8080 warehouse-inventory-api
```

Проверка контейнера и API:

```bash
docker ps
curl http://localhost:8080/health
curl http://localhost:8080/products
docker logs warehouse-api
```

Остановка и удаление контейнера:

```bash
docker stop warehouse-api
docker rm warehouse-api
```

## Пример ответа GET /health

```json
{
  "status": "ok",
  "service": "warehouse-inventory-api"
}
```

## Пример ответа GET /products

```json
[
  { "id": 1, "name": "Клавиатура", "quantity": 15, "unit": "шт." },
  { "id": 2, "name": "Мышь", "quantity": 24, "unit": "шт." },
  { "id": 3, "name": "Монитор", "quantity": 7, "unit": "шт." }
]
```

## Dockerfile

Используется многоэтапная сборка: SDK нужен для публикации приложения, а ASP.NET runtime — для запуска готовой сборки. Контейнер слушает порт 8080.

## Подтверждение из исходной сдачи

Скриншоты первоначального запуска: [сборка](evidence/build.png), [docker ps и порт 8080](evidence/docker-ps.png), [ответ GET /products](evidence/products.png), [docker logs, в том числе GET /health](evidence/docker-logs.png).
