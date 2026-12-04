// Presets for the PIADE CSV used in the intermediate defense. They remain editable mappings.
export const piadeEquipment = {
    "id": "piade-equipment-v1",
    "name": "PIADE equipment",
    "sourceSystem": "PIADE",
    "target": "Equipment",
    "sourceRecordIdColumn": "equipment_ID",
    "sourceRevision": "1",
    "fields": {
        "id": {
            "column": "equipment_ID"
        }
    }
};
export const piadeDowntime = {
    "id": "piade-downtime-v2",
    "name": "PIADE machine downtime",
    "sourceSystem": "PIADE",
    "target": "Downtime",
    "sourceRevision": "1",
    "filters": {
        "type": [
            "downtime",
            "scheduled_downtime"
        ]
    },
    "fields": {
        "id": {
            "generate": "stable_id"
        },
        "equipmentId": {
            "column": "equipment_ID"
        },
        "startAt": {
            "column": "interval_start",
            "convertTo": "datetime_utc",
            "sourceFormat": "iso8601"
        },
        "endAt": {
            "column": "end",
            "convertTo": "datetime_utc",
            "sourceFormat": "unix_seconds"
        },
        "reasonCode": {
            "column": "alarm"
        },
        "isPlanned": {
            "column": "type",
            "equals": "scheduled_downtime",
            "convertTo": "boolean"
        }
    }
};

export function matchesPiade(columns) {
    return ["equipment_ID", "interval_start", "end", "alarm", "type"].every(column => columns.includes(column));
}
