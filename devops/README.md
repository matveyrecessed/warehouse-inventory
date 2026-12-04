# Учёт складских товаров

Кладовщик ведёт карточки товаров, регистрирует поступления и выдачу, затем сохраняет снимок остатков. Проект продолжает тему КТ1 и исходный ASP.NET API из КТ3.

| Работа | Что открыть |
|---|---|
| КТ3. Контейнер | [Исходники, Dockerfile, команды и подтверждение запуска](kt3/) |
| КТ4. Compose | [Конфигурация](docker-compose.yml), [CRUD и перезапуск](#проверка-crud-и-сохранения) |
| КТ5. Архитектура | [Описание и три схемы C4](docs/architecture.md) |
| Итоговый проект | Этот README, папки services, gateway, db, docs и checks |

## Запуск

Нужны Docker с Linux-контейнерами и Compose v2. Открой терминал в папке с `docker-compose.yml`.

```sh
docker compose up -d --build
docker compose ps
curl http://localhost:8080/health
docker compose logs --tail 20
```

Первый запуск загружает образы и пакет Npgsql. Если порт 8080 занят, задай `WAREHOUSE_PORT` и используй выбранный порт в запросах. PostgreSQL хранит данные в томе `db_data`; его служебный порт доступен в сети `storage`. Демонстрационный пароль можно заменить через `WAREHOUSE_DB_PASSWORD` до первой инициализации базы.

| Сервис | Ответственность и технология |
|---|---|
| gateway | Nginx принимает HTTP на 8080 и направляет публичные маршруты в API. |
| inventory | .NET 8, Npgsql. Выполняет CRUD карточек и атомарно изменяет остаток в PostgreSQL. |
| movements | .NET 8. Принимает приход или расход, проверяет тип и количество, вызывает внутренний маршрут inventory. |
| reports | .NET 8. Запрашивает карточки у inventory, сохраняет снимок в JSON и отдаёт его по UUID. |
| db | PostgreSQL 16 хранит карточки. Сервис inventory обращается к имени db. |

## Проверка CRUD и сохранения

Проверка из корня проекта требует Python 3 и Docker. Она создаёт отдельный Compose-проект со свободным портом, проверяет реальные HTTP-коды и значения и записывает команды, ответы, список контейнеров и логи в `docs/compose-check.txt`. После проверки удаляются только временные ресурсы этого прогона.

```sh
python checks/verify.py
```

Для ручной проверки подойдут команды в Git Bash, Linux или macOS. В примерах замени 1 на id из ответа POST. Сначала создай карточку, затем уточни название.

```sh
curl -i -X POST http://localhost:8080/products -H 'Content-Type: application/json' -d '{"name":"USB cable","quantity":10,"unit":"pcs"}'
curl -i http://localhost:8080/products/1
curl -i -X PUT http://localhost:8080/products/1 -H 'Content-Type: application/json' -d '{"name":"USB-C cable","quantity":12,"unit":"pcs"}'
```

Проведи приход пяти кабелей и расход четырёх. Остаток изменится с 12 до 17, затем до 13. Попытка выдать 14 вернёт HTTP 409. Команда создания отчёта вернёт UUID и список остатков на этот момент.

```sh
curl -i -X POST http://localhost:8080/movements -H 'Content-Type: application/json' -d '{"productId":1,"type":"receipt","quantity":5}'
curl -i -X POST http://localhost:8080/movements -H 'Content-Type: application/json' -d '{"productId":1,"type":"issue","quantity":4}'
curl -i -X POST http://localhost:8080/reports
docker compose down
docker compose up -d
curl -i http://localhost:8080/products/1
curl -i http://localhost:8080/reports/UUID
curl -i -X DELETE http://localhost:8080/products/1
curl -i http://localhost:8080/products/1
```

Вместо UUID подставь идентификатор отчёта. После повторного запуска дождись ответа `/health`. Карточка должна показать 13, снимок должен открыться с прежними данными. Успешное удаление возвращает 204, последующее чтение карточки — 404. Сохранённый снимок остаётся доступен.

## Что показать на защите

1. В КТ3 контейнер обслуживает `GET /products`. В финальной версии та же сущность хранится в PostgreSQL.
2. При расходе запрос проходит через gateway и movements к inventory. Inventory блокирует строку на время транзакции и проверяет остаток перед записью. Две одновременные выдачи не могут списать один остаток дважды.
3. Обычный `docker compose down` сохраняет именованные тома. PostgreSQL открывает прежнюю базу при следующем запуске. Снимки отчётов живут отдельно в `report_files`.
4. Схемы Context, Container и Component показывают систему с точки зрения кладовщика, запущенных частей и внутреннего устройства сервиса отчётов.

