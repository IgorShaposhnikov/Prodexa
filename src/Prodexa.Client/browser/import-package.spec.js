import { test, expect } from "@playwright/test";
import { randomUUID } from "node:crypto";

for (const method of ["paste", "file"]) {
    test("JSON package via " + method + " loads, persists and replays through real API", async ({page}) => {
        const source = "package-" + randomUUID();
        const dataset = source;
        const machine = source + "-machine";
        const csv = "interval_start,equipment_ID,alarm,type,start,end,elapsed,pi,po,speed\n" +
            "2020-01-01T00:00:00Z,"+machine+",A,scheduled_downtime,1577836800,1577836860.5,60500,0,0,0\n" +
            "2020-01-01T00:02:00Z,"+machine+",A,idle,1577836920,1577836980,60000,0,0,0\n" +
            "2020-01-01T00:03:00Z,"+machine+",UNPLANNED_TEST_REASON,downtime,1577836980,1577837040.5,60500,0,0,0\n";
        await page.goto("/");
        await page.getByRole("button",{name:"Data import",exact:true}).click();
        await expect(page.getByText("API connected")).toBeVisible();
        const response = await page.request.get("/examples/piade-source.json");
        expect(response.ok()).toBeTruthy();
        const pkg = await response.json();
        pkg.source = {id:source,name:source};
        for (const mapping of pkg.mappings) {
            mapping.sourceSystem = source;
            mapping.id = source + "-" + mapping.target;
        }
        const json = JSON.stringify(pkg);
        await page.locator("#file").setInputFiles({name:"raw_data.csv",mimeType:"text/csv",buffer:Buffer.from(csv)});
        await expect(page.getByText("10 columns · 3 sample rows · not uploaded")).toBeVisible();
        await page.locator("#dataset").fill(dataset);
        async function load() {
            await page.getByRole("button",{name:"Load mapping JSON",exact:true}).first().click();
            if (method === "file") {
                await page.getByLabel("Choose mapping JSON file").setInputFiles({name:"package.json",mimeType:"application/json",buffer:Buffer.from(json)});
            } else {
                await page.locator("#package-json").fill(json);
            }
            await expect(page.locator("#package-json")).toHaveValue(json);
            await page.getByRole("button",{name:"Load profiles",exact:true}).click();
            await expect(page.locator("#message")).toContainText("2 mapping(s) loaded.");
            await expect(page.getByRole("heading",{name:"Source file · "+source})).toBeVisible();
            await expect(page.locator("#dataset")).toHaveValue(dataset);
            await expect(page.locator(".plan-row")).toHaveCount(2);
            await expect(page.locator(".plan-row").nth(0)).toContainText("Equipment");
            await expect(page.locator(".plan-row").nth(1)).toContainText("Downtime");
            for (const mapping of pkg.mappings) {
                const row = page.getByRole("row").filter({has:page.getByText(mapping.id,{exact:true})});
                await expect(row).toHaveCount(1);
                await expect(row.getByRole("checkbox")).toBeChecked();
            }
        }
        await load();
        await page.getByRole("button",{name:"Move PIADE machine downtime up"}).click();
        await expect(page.locator(".plan-row").first()).toContainText("Downtime");
        await load();
        await page.getByRole("button",{name:"Validate all"}).click();
        await expect(page.locator("#message")).toContainText("All selected mappings validated");
        const results = page.locator("section").filter({has:page.getByRole("heading",{name:"Import results",exact:true})});
        await page.getByRole("button",{name:"Import all"}).click();
        await expect(page.locator("#message")).toHaveText("Import completed for all selected mappings.");
        await expect(results.getByRole("row",{name:"PIADE equipment 3 0 1 2 Completed"})).toBeVisible();
        await expect(results.getByRole("row",{name:"PIADE machine downtime 3 1 2 0 Completed"})).toBeVisible();
        await page.reload();
        await page.getByRole("button",{name:"Data import",exact:true}).click();
        await expect(page.getByText("API connected")).toBeVisible();
        await page.locator("#file").setInputFiles({name:"raw_data.csv",mimeType:"text/csv",buffer:Buffer.from(csv)});
        await expect(page.getByText("10 columns · 3 sample rows · not uploaded")).toBeVisible();
        await page.locator("#dataset").fill(dataset);
        await page.getByRole("navigation",{name:"Import sources"}).getByRole("button",{name:source,exact:true}).click();
        await expect(page.locator(".plan-row")).toHaveCount(2);
        await expect(page.locator(".plan-row").first()).toContainText("Equipment");
        const mappingView = page.getByRole("region",{name:"Column mapping"});
        await expect(mappingView.getByRole("combobox",{name:"end field",exact:true})).toHaveValue("endAt");
        await expect(mappingView.getByRole("combobox",{name:"equipment_ID field",exact:true})).toHaveCount(2);
        await expect(mappingView.getByText("Unix seconds",{exact:true}).first()).toBeVisible();
        await expect(mappingView.getByText("Equals scheduled_downtime",{exact:true})).toBeVisible();
        const equipmentFilters = mappingView.getByLabel("Equipment row filters",{exact:true});
        await expect(equipmentFilters.getByText("Row filters · 0",{exact:true})).toBeVisible();
        await equipmentFilters.getByRole("button",{name:"Add filter",exact:true}).click();
        await expect(equipmentFilters.getByText("Row filters · 1",{exact:true})).toBeVisible();
        await expect(mappingView.getByText("Unsaved changes",{exact:true})).toBeVisible();
        await equipmentFilters.getByRole("button",{name:"Remove",exact:true}).click();
        await expect(equipmentFilters.getByText("Row filters · 0",{exact:true})).toBeVisible();
        await expect(equipmentFilters.getByRole("button",{name:"Remove",exact:true})).toHaveCount(0);
        const downtimeFilters = mappingView.getByLabel("Downtime row filters",{exact:true});
        await expect(downtimeFilters.getByText("Row filters · 1",{exact:true})).toBeVisible();
        await mappingView.getByRole("button",{name:"Collapse column mapping"}).click();
        await mappingView.getByRole("button",{name:"Expand column mapping"}).click();
        await expect(mappingView.getByRole("combobox",{name:"end field",exact:true})).toHaveValue("endAt");
        await page.getByRole("button",{name:"Import all"}).click();
        await expect(page.locator("#message")).toHaveText("Import completed for all selected mappings.");
        await expect(results.getByRole("row",{name:"PIADE equipment 3 0 0 3 Completed"})).toBeVisible();
        await expect(results.getByRole("row",{name:"PIADE machine downtime 3 1 0 2 Completed"})).toBeVisible();
        await page.getByRole("button",{name:"Import history",exact:true}).click();
        await expect(page.getByRole("row").filter({hasText:dataset})).toHaveCount(4);
        const savedEquipment = pkg.mappings.find(item => item.target === "Equipment");
        const edited = {...savedEquipment,name:"Updated equipment profile"};
        const update = await page.request.put("/api/import/mappings/"+edited.id,{data:edited});
        expect(update.status()).toBe(200);
        expect(await update.json()).toMatchObject({id:edited.id,name:edited.name});
        const historyResponse = await page.request.get("/api/import/sources/history?sourceSystem="+source+"&limit=50");
        expect(historyResponse.ok()).toBeTruthy();
        const executions = await historyResponse.json();
        const historical = executions.find(item => item.mappingId === edited.id);
        expect(JSON.parse(historical.mappingDefinitionJson).name).toBe(savedEquipment.name);
        const datasets = await page.request.get("/api/explorer/datasets?sourceSystem="+source);
        expect(datasets.status()).toBe(200);
        expect(await datasets.json()).toEqual([{sourceSystem:source,datasetId:dataset,recordCount:3}]);
        const secondDataset = dataset+"-equipment-only";
        const replay = await page.request.post("/api/import/records",{data:{sourceSystem:source,datasetId:secondDataset,records:[{recordType:"Equipment",sourceRecordId:machine,sourceRevision:"1",data:{id:machine}}]}});
        expect(replay.status()).toBe(200);
        expect(await replay.json()).toMatchObject({importedCount:0,skippedCount:1});
        const scoped = "&sourceSystem="+source+"&datasetId="+secondDataset;
        const onlyEquipment = await page.request.get("/api/equipment?limit=50"+scoped);
        expect(onlyEquipment.status()).toBe(200);
        expect(await onlyEquipment.json()).toEqual([{id:machine}]);
        const onlyEvents = await page.request.get("/api/equipment/events?limit=50"+scoped);
        expect(onlyEvents.status()).toBe(200);
        expect(await onlyEvents.json()).toEqual([]);
        const onlyCoverage = await page.request.get("/api/equipment/coverage?"+scoped.slice(1));
        expect(onlyCoverage.status()).toBe(200);
        expect(await onlyCoverage.json()).toEqual([]);
        const coverage = await page.request.get("/api/equipment/coverage?sourceSystem="+source);
        expect(coverage.status()).toBe(200);
        expect(await coverage.json()).toEqual([{
            equipmentId:machine,
            firstAt:expect.stringMatching(/^2020-01-01T00:00:00/),
            lastAt:expect.stringMatching(/^2020-01-01T00:04:00\.5/),
            eventCount:2
        }]);
        const allCoverage = await page.request.get("/api/equipment/coverage");
        expect(allCoverage.status()).toBe(200);
        expect(await allCoverage.json()).toEqual(expect.arrayContaining([expect.objectContaining({equipmentId:machine,eventCount:2})]));
        await page.getByRole("button",{name:"Analytics",exact:true}).click();
        await expect(page.getByRole("button",{name:"Open Analytics source"})).toBeEnabled();
        await page.getByRole("button",{name:"Open Analytics source"}).click();
        await page.getByRole("option",{name:source,exact:true}).click();
        await expect(page.getByRole("combobox",{name:"Analytics source"})).toHaveValue(source);
        await expect(page.getByRole("combobox",{name:"Equipment ID"})).toHaveValue(machine);
        await page.getByRole("button",{name:"Open Analytics dataset"}).click();
        await page.getByRole("option",{name:secondDataset+" · 1 revisions",exact:true}).click();
        await expect(page.getByRole("button",{name:"Run report"})).toBeDisabled();
        await expect(page.getByText("No downtime events for this source or dataset.")).toBeVisible();
        await page.getByRole("button",{name:"Open Analytics dataset"}).click();
        await page.getByRole("option",{name:dataset+" · 3 revisions",exact:true}).click();
        await expect(page.getByRole("combobox",{name:"Equipment ID"})).toHaveValue(machine);
        await expect(page.getByLabel("Period start (UTC)",{exact:true})).toHaveValue("2020-01-01T00:00");
        await expect(page.getByLabel("Period end (UTC)",{exact:true})).toHaveValue("2020-01-01T00:05");
        await page.getByRole("button",{name:"Calendar for Period start (UTC)"}).click();
        const calendar = page.getByRole("region",{name:"Choose date for Period start (UTC)"});
        await expect(calendar.getByRole("grid")).toBeVisible();
        await expect(calendar.locator("[data-calendar-prev-button]")).toBeVisible();
        await calendar.getByRole("button",{name:"Close calendar"}).click();
        await page.getByLabel("Period start (UTC)",{exact:true}).fill("2020-01-01T00:00");
        await page.getByLabel("Period end (UTC)",{exact:true}).fill("2020-01-02T00:00");
        const reportResponse = page.waitForResponse(response => response.url().includes("/api/equipment/"+machine+"/downtime?") && response.request().method()==="GET");
        await page.getByRole("button",{name:"Run report"}).click();
        const scopedReport = await reportResponse;
        expect(scopedReport.status()).toBe(200);
        expect(new URL(scopedReport.url()).searchParams.get("sourceSystem")).toBe(source);
        expect(new URL(scopedReport.url()).searchParams.get("datasetId")).toBe(dataset);
        await expect(page.getByRole("heading",{name:"Report result"})).toBeVisible();
        await page.getByRole("button",{name:"Hide filters",exact:true}).click();
        await expect(page.getByRole("combobox",{name:"Analytics dataset"})).toBeHidden();
        await expect(page.getByRole("heading",{name:"Report result"})).toBeVisible();
        await page.getByRole("button",{name:"Show filters",exact:true}).click();
        await expect(page.getByRole("combobox",{name:"Analytics dataset"})).toHaveValue(dataset+" · 3 revisions");
        expect(Number(await page.getByRole("meter",{name:"Total downtime"}).getAttribute("aria-valuenow"))).toBeCloseTo(121/60,6);
        const report = await page.request.get("/api/equipment/"+machine+"/downtime?periodStart=2020-01-01T00:00:00Z&periodEnd=2020-01-02T00:00:00Z");
        expect(report.ok()).toBeTruthy();
        expect(await report.json()).toMatchObject({eventCount:2});
        await page.getByRole("button",{name:"Data explorer",exact:true}).click();
        await page.getByRole("navigation",{name:"Explorer sources"}).getByRole("button",{name:source,exact:true}).click();
        await expect(page.getByRole("cell",{name:machine,exact:true})).toHaveCount(2);
        await expect(page.getByRole("navigation",{name:"Explorer sources"}).getByRole("button",{name:source,exact:true})).toHaveClass(/active/);
        await expect(page.getByRole("navigation",{name:"Explorer sources"}).getByRole("button",{name:"All sources",exact:true})).not.toHaveClass(/active/);
        await page.getByRole("button",{name:"Open Explorer dataset"}).click();
        await page.getByRole("option",{name:secondDataset+" · 1 revisions",exact:true}).click();
        await expect(page.getByText("No matching records.",{exact:true})).toBeVisible();
        await page.getByRole("button",{name:"Open Explorer dataset"}).click();
        await page.getByRole("option",{name:dataset+" · 3 revisions",exact:true}).click();
        await expect(page.getByRole("cell",{name:machine,exact:true})).toHaveCount(2);
        await page.getByRole("button",{name:"Hide filters",exact:true}).click();
        await expect(page.getByRole("combobox",{name:"Explorer dataset"})).toBeHidden();
        await expect(page.getByRole("cell",{name:machine,exact:true})).toHaveCount(2);
        await page.getByRole("button",{name:"Show filters",exact:true}).click();
        await expect(page.getByRole("combobox",{name:"Explorer dataset"})).toHaveValue(dataset+" · 3 revisions");
        await page.getByLabel("Search records",{exact:true}).fill("UNPLANNED_TEST_REASON");
        await page.getByRole("button",{name:"Search",exact:true}).click();
        await expect(page.getByRole("cell",{name:machine,exact:true})).toHaveCount(1);
        await expect(page.getByRole("cell",{name:"UNPLANNED_TEST_REASON",exact:true})).toBeVisible();
        await page.getByRole("button",{name:"Clear",exact:true}).click();
        await expect(page.getByRole("cell",{name:machine,exact:true})).toHaveCount(2);
        await page.getByRole("button",{name:"Open Record sort direction"}).click();
        await page.getByRole("option",{name:"Descending",exact:true}).click();
        const eventTable = page.locator(".workspace-section:not([hidden]) table");
        await expect(eventTable.getByRole("row").nth(1)).toContainText("2020-01-01T00:03:00");
        const filteredEvents = await page.request.get("/api/equipment/events?sourceSystem="+source+"&search=UNPLANNED_TEST_REASON&descending=true&limit=1");
        expect(filteredEvents.status()).toBe(200);
        expect(await filteredEvents.json()).toEqual([expect.objectContaining({equipmentId:machine,reasonCode:"UNPLANNED_TEST_REASON"})]);
        await page.getByRole("navigation",{name:"Explorer record types"}).getByRole("button",{name:"Equipment",exact:true}).click();
        const equipmentRows = await page.request.get("/api/equipment?sourceSystem="+source);
        expect(equipmentRows.status()).toBe(200);
        expect(await equipmentRows.json()).toEqual([{id:machine}]);
        await expect(page.getByRole("cell",{name:machine,exact:true})).toHaveCount(1);
        const download = page.waitForEvent("download");
        await page.getByRole("button",{name:"Export current page (CSV)"}).click();
        expect((await download).suggestedFilename()).toMatch(/equipment-.*-page-1\.csv$/);
        await page.getByRole("button",{name:"Inspect record "+machine,exact:true}).click();
        const details = page.getByRole("dialog",{name:"Record details"});
        await expect(details.getByText(machine,{exact:true})).toBeVisible();
        await details.getByRole("button",{name:"View source revisions"}).click();
        await expect(page.getByLabel("Canonical target ID")).toHaveValue(machine);
        await expect(page.getByRole("heading",{name:"Source revisions",exact:true})).toBeVisible();
        await expect(page.getByRole("row").filter({has:page.getByRole("cell",{name:"Equipment",exact:true})})).toHaveCount(1);
        const provenance = await page.request.get("/api/explorer/provenance?sourceSystem="+source+"&targetId="+machine);
        expect(provenance.status()).toBe(200);
        expect(await provenance.json()).toEqual([expect.objectContaining({sourceSystem:source,recordType:"Equipment",targetId:machine,sourceRevision:"1"})]);
    });
}
