import { test, expect } from "@playwright/test";
import { randomUUID } from "node:crypto";

test("compares equipment and calculates non-overlapping downtime buckets", async ({page}) => {
    const source = "analytics-"+randomUUID();
    const first = source+"-a";
    const second = source+"-b";
    const record = (recordType, data) => ({recordType,sourceRecordId:data.id,sourceRevision:"1",data});
    const event = (id,equipmentId,startAt,endAt) => record("Downtime",{id:source+id,equipmentId,startAt,endAt,reasonCode:"A",isPlanned:false});
    await page.goto("/");
    const imported = await page.request.post("/api/import/records",{data:{sourceSystem:source,records:[
        record("Equipment",{id:first}),record("Equipment",{id:second}),
        event("-1",first,"2020-01-01T00:00:00Z","2020-01-01T02:00:00Z"),
        event("-2",first,"2020-01-01T01:00:00Z","2020-01-01T03:00:00Z"),
        event("-3",second,"2020-01-01T00:00:00Z","2020-01-01T01:00:00Z")
    ]}});
    expect(imported.status()).toBe(200);
    const query = new URLSearchParams({sourceSystem:source,periodStart:"2020-01-01T00:00:00Z",periodEnd:"2020-01-01T04:00:00Z",buckets:"4"});
    const response = await page.request.get("/api/equipment/"+first+"/trend?"+query);
    expect(response.status()).toBe(200);
    const buckets = await response.json();
    expect(buckets.map(item=>item.downtimeMinutes)).toEqual([60,60,60,0]);
    expect(buckets.map(item=>item.availabilityPercent)).toEqual([0,0,0,100]);
    await page.getByRole("button",{name:"Analytics",exact:true}).click();
    await page.getByRole("button",{name:"Open Analytics source"}).click();
    await page.getByRole("option",{name:source,exact:true}).click();
    await expect(page.getByRole("combobox",{name:"Equipment ID",exact:true})).toHaveValue(first);
    await page.getByRole("button",{name:"Open Compare equipment"}).click();
    await page.getByRole("option",{name:second,exact:true}).click();
    await page.getByLabel("Period end (UTC)",{exact:true}).fill("2020-01-01T04:00");
    await page.getByRole("button",{name:"Run report"}).click();
    await expect(page.getByRole("heading",{name:"Equipment comparison"})).toBeVisible();
    await expect(page.getByRole("meter",{name:first+" availability",exact:true})).toHaveAttribute("aria-valuenow","25");
    await expect(page.getByRole("meter",{name:second+" availability",exact:true})).toHaveAttribute("aria-valuenow","75");
    await page.getByRole("button",{name:"Load trend"}).click();
    await expect(page.getByRole("img",{name:"Downtime minutes by reporting interval"})).toBeVisible();
    await expect(page.locator('svg[aria-label="Downtime minutes by reporting interval"] rect')).toHaveCount(12);
});
