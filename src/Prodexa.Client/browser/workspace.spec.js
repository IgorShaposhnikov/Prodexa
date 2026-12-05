import { test, expect } from "@playwright/test";

async function openImport(page) {
    await page.goto("/");
    await expect(page.getByRole("heading", {name:"Stored data"})).toBeVisible();
    await page.getByRole("button",{name:"Data import",exact:true}).click();
    await expect(page.getByText("API connected")).toBeVisible();
}

test("drop CSV before source registration, configure with Bits UI, import and replay", async ({page}) => {
    const id = "ui-" + Date.now();
    await openImport(page);
    const zone = page.getByRole("region",{name:"CSV file drop area"});
    const transfer = await page.evaluateHandle(id => {
        const data = new DataTransfer();
        data.items.add(new File(["machine_id\n"+id+"\n"],id+".csv",{type:"text/csv"}));
        return data;
    },id);
    await zone.dispatchEvent("dragenter",{dataTransfer:transfer});
    await expect(zone).toHaveClass(/dragging/);
    await zone.dispatchEvent("dragover",{dataTransfer:transfer});
    await zone.dispatchEvent("drop",{dataTransfer:transfer});
    await transfer.dispose();
    await expect(page.getByText("1 columns · 1 sample rows · not uploaded")).toBeVisible();
    await expect(page.getByRole("cell",{name:"machine_id",exact:true}).or(page.getByRole("columnheader",{name:"machine_id",exact:true}))).toBeVisible();
    await expect(page.getByRole("heading",{name:"Source file",exact:true})).toBeVisible();
    await expect(page.getByRole("button",{name:"Import all",exact:true})).toHaveCount(0);
    await page.locator("#dataset").fill(id + "-dataset");
    await page.getByRole("button",{name:"+ Add",exact:true}).click();
    await page.getByLabel("Source ID",{exact:true}).fill(id);
    await page.getByLabel("Display name").fill(id);
    await page.getByRole("button",{name:"Register source"}).click();
    await expect(page.getByRole("heading",{name:"Source file · "+id})).toBeVisible();
    await expect(page.getByText("1 columns · 1 sample rows · not uploaded")).toBeVisible();
    await expect(page.locator("#dataset")).toHaveValue(id + "-dataset");

    await page.getByRole("button",{name:"+ New mapping",exact:true}).click();
    await expect(page.getByRole("heading",{name:"Mapping editor",exact:true})).toBeVisible();
    await page.locator("#profile-id").fill(id);
    await page.locator("#profile-name").fill("Browser equipment");
    await page.getByRole("button",{name:"Open " + "Target model",exact:true}).click();
    await page.getByRole("option",{name:"Equipment",exact:true}).click();
    await page.getByRole("button",{name:"Open " + "id mapping type",exact:true}).click();
    await page.getByRole("option",{name:"CSV column",exact:true}).click();
    await page.getByRole("button",{name:"Open " + "id CSV column",exact:true}).click();
    await page.getByRole("option",{name:"machine_id",exact:true}).click();
    await page.getByRole("tab",{name:"JSON editor"}).click();
    await expect(page.locator("#mapping-json")).toHaveValue(/machine_id/);
    await page.getByRole("tab",{name:"Visual editor"}).click();
    await page.getByRole("button",{name:"Use mapping"}).click();

    await page.getByRole("button",{name:"Validate all"}).click();
    await expect(page.getByText("All selected mappings validated against the sample. No records saved.")).toBeVisible();
    await page.getByRole("button",{name:"Import all"}).click();
    await expect(page.getByText("Import completed for all selected mappings.")).toBeVisible();
    await page.getByRole("button",{name:"Import all"}).click();
    await expect(page.getByText("Import completed for all selected mappings.")).toBeVisible();
    const results = page.locator("section").filter({has:page.getByRole("heading",{name:"Import results",exact:true})});
    await expect(results.getByRole("row",{name:"Browser equipment 1 0 0 1 Completed"})).toBeVisible();
    await page.getByRole("button",{name:"Import history",exact:true}).click();
    await expect(page.getByRole("heading",{name:"Import history · "+id})).toBeVisible();
    await expect(page.getByRole("row").filter({hasText:"Completed"})).toHaveCount(2);
    await page.getByRole("button",{name:"Overview",exact:true}).click();
    const source = page.getByRole("navigation",{name:"Source systems"}).getByRole("button",{name:new RegExp(id)});
    await source.click();
    await expect(page.getByRole("heading",{name:"Records by type"})).toBeVisible();
    await expect(page.getByRole("cell",{name:"Equipment",exact:true})).toBeVisible();
});

test("source package runs two PIADE profiles in order and records both executions", async ({page}) => {
    await openImport(page);
    const dataset = "piade-browser-" + Date.now();
    await page.locator("#file").setInputFiles({name:"raw_data.csv",mimeType:"text/csv",buffer:Buffer.from("interval_start,equipment_ID,alarm,type,start,end,elapsed,pi,po,speed\n2020-01-01 11:21:28.907000+00:00,s_1,A_000,scheduled_downtime,1577877688.907,1577877751.957,63050,59916598,59517799,0\n2020-01-01 11:22:31.957000+00:00,s_1,A_000,idle,1577877751.957,1577877782.7970002,30840,59916598,59517799,0\n2020-01-01 14:18:44.317000+00:00,s_1,A_065,downtime,1577888324.3170002,1577888562.167,237850,59917286,59518470,0\n")});
    await expect(page.getByText("10 columns · 3 sample rows · not uploaded")).toBeVisible();
    await page.locator("#dataset").fill(dataset);
    await page.getByRole("button",{name:"Load example source package"}).click();
    await expect(page.locator("#package-json")).toHaveValue(/piade-downtime-v2/);
    await page.getByRole("button",{name:"Load profiles",exact:true}).click();
    await expect(page.getByRole("heading",{name:"Source file · PIADE"})).toBeVisible();
    await expect(page.locator("#dataset")).toHaveValue(dataset);
    await expect(page.getByText("10 columns · 3 sample rows · not uploaded")).toBeVisible();
    await expect(page.locator(".plan-row").first()).toContainText("Equipment");
    await expect(page.locator(".plan-row").last()).toContainText("Downtime");
    await page.getByRole("button",{name:"Import all"}).click();
    await expect(page.getByText("Import completed for all selected mappings.")).toBeVisible();
    const results = page.locator("section").filter({has:page.getByRole("heading",{name:"Import results",exact:true})});
    await expect(results.getByRole("row",{name:"PIADE machine downtime 3 1 2 0 Completed"})).toBeVisible();
    await page.getByRole("button",{name:"Import all"}).click();
    await expect(page.getByText("Import completed for all selected mappings.")).toBeVisible();
    await expect(results.getByRole("row",{name:"PIADE machine downtime 3 1 0 2 Completed"})).toBeVisible();
    await page.getByRole("button",{name:"Import history",exact:true}).click();
    await expect(page.getByRole("row").filter({hasText:dataset})).toHaveCount(4);
    await page.getByRole("button",{name:"Analytics",exact:true}).click();
    await page.getByRole("button",{name:"Open Equipment ID"}).click();
    await page.getByRole("option",{name:"s_1",exact:true}).click();
    await page.getByLabel("Period start (UTC)",{exact:true}).fill("2020-01-01T00:00");
    await page.getByLabel("Period end (UTC)",{exact:true}).fill("2020-01-02T00:00");
    await page.getByRole("button",{name:"Run report"}).click();
    await expect(page.getByRole("heading",{name:"Report result"})).toBeVisible();
});


test("first CSV opens preview and source registration without an empty selector", async ({page}) => {
    await page.route("**/api/import/sources", async route => {
        if (route.request().method() === "GET") await route.fulfill({json:[]});
        else await route.continue();
    });
    await openImport(page);
    await page.locator("#file").setInputFiles({name:"first.csv",mimeType:"text/csv",buffer:Buffer.from("machine_id\nsample-machine\n")});
    await expect(page.getByRole("cell",{name:"sample-machine",exact:true})).toBeVisible();
    await expect(page.getByRole("heading",{name:"Add source",exact:true})).toBeVisible();
    await expect(page.getByRole("combobox",{name:"Data source",exact:true})).toHaveCount(0);
    await expect(page.getByRole("button",{name:"Import all",exact:true})).toHaveCount(0);
});


test("column-first mapping appears before source selection and checks required fields", async ({page}) => {
    await openImport(page);
    await page.locator("#file").setInputFiles({name:"columns.csv",mimeType:"text/csv",buffer:Buffer.from("machine,end\ncolumn-machine,1577877751.957\n")});
    const mapping = page.getByRole("region",{name:"Column mapping"});
    await expect(mapping).toBeVisible();
    await mapping.getByRole("button",{name:"Open " + "machine entity",exact:true}).click();
    await page.getByRole("option",{name:"Equipment",exact:true}).click();
    await mapping.getByRole("button",{name:"Open " + "machine field",exact:true}).click();
    await page.getByRole("option",{name:"id *",exact:true}).click();
    await expect(mapping.getByRole("button",{name:"Add to import plan"})).toBeDisabled();
    const id = "columns-" + Date.now();
    await page.getByRole("button",{name:"+ Add",exact:true}).click();
    await page.getByLabel("Source ID",{exact:true}).fill(id);
    await page.getByRole("button",{name:"Register source"}).click();
    await expect(mapping.getByRole("combobox",{name:"machine field",exact:true})).toHaveValue("id *");
    await mapping.getByRole("button",{name:"Add to import plan"}).click();
    await expect(page.locator(".plan-row")).toHaveCount(1);
    await page.getByRole("button",{name:"Validate all"}).click();
    await expect(page.getByText("All selected mappings validated against the sample. No records saved.")).toBeVisible();
});


test("graph visualization is a separate workspace", async ({page}) => {
    await page.goto("/");
    await page.getByRole("button",{name:"Graph",exact:true}).click();
    await expect(page.getByRole("heading",{name:"Graph visualization",exact:true})).toBeVisible();
    await expect(page.getByRole("heading",{name:"Object catalog",exact:true})).toBeVisible();
    await page.getByRole("button",{name:"Objects",exact:true}).click();
    await expect(page.getByRole("heading",{name:"Objects",exact:true})).toBeVisible();
});


test("column mapper keeps duplicate assignments aligned and supports searchable CSV values", async ({page}) => {
    await openImport(page);
    const source = "manual-" + Date.now();
    const file = "machine,start,end,type,alarm\n" + Array.from({length:21},(_,i)=>source+",2020-01-01T00:00:00Z,1577836860,scheduled_downtime,A_"+i).join("\n") + "\n"+source+",2020-01-01T00:01:00Z,1577836920,downtime,A_99\n";
    await page.locator("#file").setInputFiles({name:"manual.csv",mimeType:"text/csv",buffer:Buffer.from(file)});
    await expect(page.getByText("CSV value suggestions ready.")).toBeVisible();
    await page.getByRole("button",{name:"+ Add",exact:true}).click();
    await page.getByLabel("Source ID",{exact:true}).fill(source);
    await page.getByRole("button",{name:"Register source"}).click();
    const mapping = page.getByRole("region",{name:"Column mapping"});
    const row = name => mapping.locator(".column-map-row").filter({has:page.getByText(name,{exact:true})});
    async function assign(scope,entity,field) {
        await scope.getByRole("combobox").first().click();
        await expect(page.getByRole("listbox")).toBeVisible();
        await scope.getByRole("combobox").first().fill(entity);
        await page.getByRole("option",{name:entity,exact:true}).click();
        await scope.getByRole("combobox").nth(1).click();
        await scope.getByRole("combobox").nth(1).fill(field);
        await page.getByRole("option",{name:new RegExp("^"+field+"( \\*)?$")}).click();
    }
    const entitySearch = row("machine").getByRole("combobox").first();
    await entitySearch.click();
    await entitySearch.fill("e");
    await expect(page.getByRole("listbox").getByRole("option").first()).toHaveText("Equipment");
    await expect(page.getByRole("listbox").getByRole("option").nth(1)).toHaveText("Execution");
    await expect(page.getByRole("option",{name:"Downtime",exact:true})).toHaveCount(0);
    await expect(page.getByRole("option",{name:"Not mapped",exact:true})).toHaveCount(0);
    await entitySearch.fill("time");
    await expect(page.getByRole("option",{name:"Downtime",exact:true})).toBeVisible();
    await entitySearch.press("Escape");
    await assign(row("machine"),"Equipment","id");
    await row("machine").getByRole("button",{name:"Add destination for machine"}).click();
    await assign(row("machine").nth(1),"Downtime","equipmentId");
    await assign(row("start"),"Downtime","startAt");
    await assign(row("end"),"Downtime","endAt");
    const endSettings = row("end").locator("details");
    await endSettings.locator("summary").click();
    await row("end").getByRole("button",{name:"Open Downtime.endAt timestamp format"}).click();
    await page.getByRole("option",{name:"Unix seconds",exact:true}).click();
    await endSettings.locator("summary").click();
    await expect(endSettings.locator("summary")).toHaveText("Unix seconds");
    await expect(row("end").getByRole("combobox",{name:"Downtime.endAt timestamp format"})).not.toBeVisible();
    await assign(row("alarm"),"Downtime","reasonCode");
    await assign(row("type"),"Downtime","isPlanned");
    await row("type").locator("details summary").click();
    await row("type").getByLabel("Compare to value").check();
    await row("type").getByRole("button",{name:"Open True when equal to"}).click();
    await page.getByRole("option",{name:"scheduled_downtime",exact:true}).click();
    const equipment = mapping.locator("details.mapping-settings").filter({hasText:"Equipment profile settings"});
    await equipment.getByRole("button",{name:"Open Equipment source record ID column"}).click();
    await page.getByRole("option",{name:"machine",exact:true}).click();
    const downtime = mapping.locator("details.mapping-settings").filter({hasText:"Downtime profile settings"});
    await expect(downtime.getByText("ID will be generated automatically (stable ID).")).toBeVisible();
    await downtime.getByRole("button",{name:"Add filter",exact:true}).click();
    await downtime.getByRole("button",{name:"Open Downtime filter 1 column"}).click();
    await page.getByRole("option",{name:"type",exact:true}).click();
    await downtime.getByRole("button",{name:"Open Downtime allowed values"}).click();
    await page.getByRole("option",{name:"downtime",exact:true}).click();
    await downtime.getByRole("button",{name:"Open Downtime allowed values"}).click();
    await page.getByRole("option",{name:"scheduled_downtime",exact:true}).click();
    await expect(downtime.getByRole("button",{name:"Remove downtime",exact:true})).toBeVisible();
    await expect(downtime.getByRole("button",{name:"Remove scheduled_downtime",exact:true})).toBeVisible();
    const tagControl = downtime.locator("[data-tag-control]");
    await expect(tagControl.getByRole("button",{name:"Remove downtime",exact:true})).toBeVisible();
    await expect(tagControl.getByRole("button",{name:"Remove scheduled_downtime",exact:true})).toBeVisible();
    await expect(tagControl.getByRole("combobox")).toHaveValue("");
    await expect(downtime.getByText("Blank CSV value",{exact:true})).toHaveCount(0);
    const filters = downtime.locator("details");
    await filters.locator("summary").click();
    await expect(tagControl).not.toBeVisible();
    await filters.locator("summary").click();
    await expect(tagControl.getByRole("button",{name:"Remove downtime",exact:true})).toBeVisible();
    const fieldX = async scope => (await scope.getByRole("combobox").nth(1).boundingBox()).x;
    expect(Math.abs(await fieldX(row("machine").first()) - await fieldX(row("alarm")))).toBeLessThan(1);
    await mapping.getByRole("button",{name:"Add to import plan"}).click();
    await expect(page.locator(".plan-row")).toHaveCount(2);
    await expect(row("machine").nth(1).getByRole("combobox").nth(1)).toHaveValue("equipmentId *");
    await expect(downtime.getByRole("button",{name:"Remove scheduled_downtime",exact:true})).toBeVisible();
    await mapping.getByRole("button",{name:"Update import plan"}).click();
    await expect(page.locator(".plan-row")).toHaveCount(2);
    await page.getByRole("button",{name:"Validate all"}).click();
    await expect(page.getByText("All selected mappings validated against the sample. No records saved.")).toBeVisible();
});
