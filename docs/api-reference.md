# HTTP API

Базовый адрес локального API: http://localhost:5080. Swagger: /swagger в Development. JSON использует camelCase для имён свойств; значения target и recordType соответствуют именам поддерживаемых моделей. Контракты ниже описывают реализованные операции, а не предлагаемые новые endpoints.

## 1. Импорт и источники

| Метод и путь | Назначение |
| --- | --- |
| GET /api/import/targets | Каталог целевых сущностей и полей |
| GET /api/import/sources | Зарегистрированные и ранее использованные источники |
| POST /api/import/sources | Регистрация источника |
| GET /api/import/sources/history | История CSV-попыток для sourceSystem |
| GET /api/import/mappings | Список сохранённых профилей |
| GET /api/import/mappings/{id} | Конкретный профиль |
| POST /api/import/mappings | Создание профиля, 201 |
| POST /api/import/mappings/preview | Проверка образца без записи |
| POST /api/import/mappings/{id}/import | Полный CSV, multipart/form-data, поле file, query datasetId |
| POST /api/import/records | Атомарный JSON-пакет |
| POST /api/import/downtime-csv | CSV фиксированного формата простоев, query sourceSystem |
| POST /api/import/material-movements-csv | CSV фиксированного формата движений, query sourceSystem |

Для источника POST принимает объект {"id":"MES","name":"Manufacturing execution system"}. История принимает sourceSystem, offset (по умолчанию 0) и limit (по умолчанию 50, диапазон 1–100). Регистрация не подтверждает подлинность внешней системы. Старые источники, присутствующие в записях и профилях, также видны в списке.

### JSON-пакет

POST /api/import/records, Content-Type: application/json:

```json
{
  "sourceSystem": "EXAMPLE-MES",
  "records": [
    {
      "recordType": "Equipment",
      "sourceRecordId": "machine-01",
      "sourceRevision": "1",
      "data": { "id": "EXAMPLE-EQ-01" }
    },
    {
      "recordType": "Downtime",
      "sourceRecordId": "event-01",
      "sourceRevision": "1",
      "data": {
        "id": "EXAMPLE-D-01",
        "equipmentId": "EXAMPLE-EQ-01",
        "startAt": "2026-11-01T08:00:00Z",
        "endAt": "2026-11-01T08:30:00Z",
        "reasonCode": "Mechanical",
        "isPlanned": false
      }
    }
  ]
}
```

Пример содержит зависимое событие и его оборудование. Допускается 1–500 записей, размер запроса до 1 MiB. При успешной записи результат содержит sourceSystem, importedCount и skippedCount. Ошибка откатывает текущий JSON-пакет. Существующие канонические записи не переписываются.

Поддерживаемые 18 типов: PlanTask, PlanTaskRevision, Execution, Equipment, Downtime, MaterialDefinition, MaterialDefinitionVersion, MaterialLot, MaterialMovement, ConsumptionNorm, PlanTaskNorm, ObjectType, ProductionObject, RelationType, ObjectRelation, ParameterDefinition, ObjectParameter, ObjectAlias. Для точных полей используйте каталог целей и Swagger.

### Preview

POST /api/import/mappings/preview:

```json
{
  "mapping": {
    "id": "example-machines-v1",
    "name": "Equipment import",
    "sourceSystem": "EXAMPLE-MES",
    "target": "Equipment",
    "sourceRevision": "1",
    "sourceRecordIdColumn": "machine",
    "fields": {
      "id": { "column": "machine" }
    }
  },
  "datasetId": "example-machines",
  "rows": [
    { "machine": "EXAMPLE-EQ-01" },
    { "machine": "EXAMPLE-EQ-02" }
  ]
}
```

Ответ содержит rowsScanned, filteredRows и records — преобразованные ImportRecordRequest. При внешнем разрешении objectReferences описывает namespace ссылок. Preview может принимать несохранённый профиль. Идентичность по позиции совпадает с импортом, только если образец состоит из первых последовательных записей. Запрос не создаёт SourceRecord и не подтверждает существование всех внешних ссылок.

### Полная загрузка

После создания профиля отправьте файл (PowerShell):

```powershell
curl.exe -X POST "http://localhost:5080/api/import/mappings/piade-equipment-v1/import?datasetId=piade-full" -F "file=@raw_data.csv"
```

На успехе возвращаются rowsScanned, filteredRows, importedCount, skippedCount. Для полного прохода число Scanned = Filtered + Imported + Skipped. Ошибка поздней строки не откатывает предыдущие завершённые пакеты. Профиль должен существовать до запроса.

Фиксированные CSV endpoints принимают text/csv, не multipart. Их точные форматы приведены в [importing.md](importing.md). Старый endpoint /api/import/csv/inspect удалён: оригинальный образец читает браузер.

## 2. Чтение объектов и хранилища

| GET path | Query / результат |
| --- | --- |
| /api/storage-overview | Счётчики и сводка принятых ревизий по источникам |
| /api/object-types | Категории |
| /api/relation-types | Типы отношений |
| /api/parameter-definitions | Определения параметров |
| /api/objects | typeId, search; каталог |
| /api/objects/{id} | Канонический объект |
| /api/objects/{id}/relations | Прямые входящие и исходящие связи |
| /api/objects/{id}/parameters | parameterId; наблюдения от новых к старым |
| /api/objects/{id}/aliases | Внешние идентификаторы |
| /api/object-aliases/resolve | sourceSystem, externalId; разрешённый объект |
| /api/objects/{id}/graph | depth, direction, limit; графовое окружение |

Пагинируемые списки принимают offset >= 0 и limit 1–500 (по умолчанию 100). Поиск объектов — чувствительное к регистру вхождение в ID или имя. Graph использует собственный лимит рёбер 1–500 (по умолчанию 500), глубину 0–5 (по умолчанию 2), направление outgoing, incoming или both (по умолчанию both). Truncated означает, что бюджет рёбер ограничил результат. См. [граф](graph-guide.md).

## 3. Аналитические запросы

| GET path | Обязательные параметры |
| --- | --- |
| /api/production/overdue-tasks | asOf |
| /api/equipment/{equipmentId}/downtime | periodStart, periodEnd |
| /api/materials/consumption-variance | asOf |

Передавайте время с явным смещением или Z. При передаче + в query string его необходимо URL-кодировать. Пример:

```powershell
curl.exe "http://localhost:5080/api/equipment/s_1/downtime?periodStart=2020-01-01T00:00:00Z&periodEnd=2020-01-02T00:00:00Z"
```

Смысл результата, формулы и контрольные данные описаны в [analytics.md](analytics.md).

## 4. Ошибки и безопасность

| Код | Типичная причина |
| --- | --- |
| 400 | Некорректный профиль, значение, формат, отсутствующая ссылка, неверные параметры |
| 404 | Неизвестный профиль, объект или алиас в соответствующем read endpoint |
| 409 | Конфликт исходной ревизии, канонического ID или ID сохранённого профиля |
| 413 | Превышение ограничения HTTP request body |
| 500 | Необработанная ошибка или несогласованность хранилища |

У отдельных контроллеров сообщения имеют текстовый формат; не следует предполагать единый JSON-контракт всех ошибок. Клиент скрывает серверные stack traces; подробности 500 ищите в консоли API. Ошибка 409 не является предложением автоматически увеличить ревизию. Порядок восстановления — [troubleshooting.md](troubleshooting.md).

Нет публичного контракта редактирования или удаления сохранённых профилей, произвольного Cypher, массового изменения канонических записей и аутентификации. API нельзя выставлять в недоверенную сеть.
