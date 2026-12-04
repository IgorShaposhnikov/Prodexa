import { test, expect } from "@playwright/test";
import { readFile } from "node:fs/promises";
import { randomUUID } from "node:crypto";

async function openImport(page) {
    await page.goto("/");
    await page.getByRole("button",{name:"Data import",exact:true}).click();
    await expect(page.getByText("API connected")).toBeVisible();
}

async function noOverflow(page) {
    const overflow = await page.evaluate(() => {
        const visible = [...document.querySelectorAll(".workspace-section:not([hidden]) .panel, .workspace-section:not([hidden]) .workspace-content, .topbar")];
        return visible.filter(element => element.scrollWidth > element.clientWidth + 2)
            .map(element => ({className:element.className, width:element.clientWidth, scrollWidth:element.scrollWidth}));
    });
    expect(overflow).toEqual([]);
}

for (const width of [390, 768, 1024, 1440]) {
    test("workspace layout and theme at "+width+"px", async ({page}, info) => {
        await page.setViewportSize({width,height:900});
        const errors = [];
        page.on("pageerror", error => errors.push(error.message));
        await page.goto("/");
        await expect(page.getByRole("heading",{name:"Stored data"})).toBeVisible();
        for (const theme of ["Light","Dark"]) {
            await page.getByRole("button",{name:"Appearance"}).click();
            await page.getByRole("menuitem",{name:new RegExp(theme,"i")}).click();
            await expect(page.locator("html")).toHaveAttribute("data-theme",theme.toLowerCase());
            for (const [name,heading] of [["Overview","Stored data"],["Data model","Register definition"],["Objects","Object catalog"],["Graph","Graph visualization"],["Analytics","Equipment downtime"],["Data import","Source file"]]) {
                await page.getByRole("button",{name,exact:true}).click();
                await expect(page.getByRole("heading",{name:heading,exact:true})).toBeVisible();
                await noOverflow(page);
                await info.attach(theme+"-"+name+".png",{body:await page.screenshot(),contentType:"image/png"});
            }
        }
        await page.locator("#file").setInputFiles({name:"a".repeat(90)+".csv",mimeType:"text/csv",buffer:Buffer.from("machine_identifier,very_long_column_name_for_testing\n"+"m".repeat(120)+",data\n")});
        await expect(page.getByRole("region",{name:"Column mapping"})).toBeVisible();
        await noOverflow(page);
        await page.getByRole("button",{name:"Open machine_identifier entity"}).click();
        await expect(page.getByRole("listbox")).toBeVisible();
        await page.getByRole("option",{name:"Equipment",exact:true}).click();
        await page.getByRole("button",{name:"Open machine_identifier field"}).click();
        await page.getByRole("option",{name:"id *",exact:true}).click();
        await noOverflow(page);
        await info.attach("mapping.png",{body:await page.screenshot(),contentType:"image/png"});
        expect(errors).toEqual([]);
    });
}

test("conflicting saved package is visible as a dismissible notification and leaves plan intact", async ({page}) => {
    const source = "conflict-"+randomUUID();
    await openImport(page);
    const mapping = {id:source,name:source,sourceSystem:source,target:"Equipment",sourceRevision:"1",fields:{id:{column:"machine"}}};
    const response = await page.request.post("/api/import/mappings",{data:mapping});
    expect(response.ok()).toBeTruthy();
    await page.reload();
    await page.getByRole("button",{name:"Data import",exact:true}).click();
    await expect(page.getByText("API connected")).toBeVisible();
    await page.locator("#file").setInputFiles({name:"machines.csv",mimeType:"text/csv",buffer:Buffer.from("machine\n"+source+"\n")});
    await page.getByRole("button",{name:"Load mapping JSON",exact:true}).first().click();
    await page.locator("#package-json").fill(JSON.stringify({source:{id:source,name:source},mappings:[mapping]}));
    await page.getByRole("button",{name:"Load profiles",exact:true}).click();
    await expect(page.locator(".plan-row")).toHaveCount(1);
    await page.getByRole("button",{name:"Load mapping JSON",exact:true}).first().click();
    await page.locator("#package-json").fill(JSON.stringify({source:{id:source,name:source},mappings:[{...mapping,fields:{id:{constant:"different"}}}]}));
    await page.getByRole("button",{name:"Load profiles",exact:true}).click();
    const toast = page.getByRole("alert",{name:"Import notification"});
    await expect(toast).toContainText("already exists with different rules");
    const bounds = await toast.boundingBox();
    expect(bounds.y).toBeGreaterThanOrEqual(0);
    expect(bounds.y+bounds.height).toBeLessThanOrEqual(page.viewportSize().height);
    await expect(page.locator(".plan-row")).toHaveCount(1);
    await expect(page.locator("#package-json")).toHaveValue(/different/);
    await toast.getByRole("button",{name:"Dismiss notification"}).click();
    await expect(toast).toHaveCount(0);
    await expect(page.locator("#message")).toContainText("already exists with different rules");
});

test("graph traverses actual AGE objects and supports navigation and zoom", async ({page}) => {
    await page.goto("/");
    const sample = JSON.parse(await readFile(new URL("../../../samples/traceability-demo.json",import.meta.url),"utf8"));
    const response = await page.request.post("/api/import/records",{data:sample});
    expect(response.ok()).toBeTruthy();
    await page.getByRole("button",{name:"Graph",exact:true}).click();
    await page.getByLabel("Identifier or name").fill("TRACE-SHEET-01");
    await page.getByRole("button",{name:"Search",exact:true}).click();
    await page.getByRole("button",{name:/Sheet 01 TRACE-SHEET-01/}).click();
    await expect(page.getByText("4 objects · 3 relationships")).toBeVisible();
    await page.getByRole("button",{name:"Open Depth"}).click();
    await page.getByRole("option",{name:"0",exact:true}).click();
    await page.getByRole("button",{name:"Update graph"}).click();
    await expect(page.getByText("1 objects · 0 relationships")).toBeVisible();
    await page.getByRole("button",{name:"Open Depth"}).click();
    await page.getByRole("option",{name:"2",exact:true}).click();
    await page.getByRole("button",{name:"Open Direction"}).click();
    await page.getByRole("option",{name:"Outgoing",exact:true}).click();
    await page.getByRole("button",{name:"Update graph"}).click();
    await expect(page.getByText("4 objects · 3 relationships")).toBeVisible();
    const graph = page.getByRole("region",{name:"Scrollable production graph"});
    await expect(graph.getByRole("button")).toHaveCount(4);
    await page.getByRole("button",{name:"Zoom in"}).click();
    await expect(page.getByText("125%",{exact:true})).toBeVisible();
    await page.getByRole("button",{name:"Reset view"}).click();
    await expect(page.getByText("100%",{exact:true})).toBeVisible();
    await graph.getByRole("button",{name:"Explore Billet 01, TRACE-BILLET-01"}).click();
    await expect(page.getByRole("heading",{name:"Billet 01",exact:true})).toBeVisible();
    await expect(page.getByText("3 objects · 2 relationships")).toBeVisible();
    await page.getByRole("button",{name:"Objects",exact:true}).click();
    await page.locator(".workspace-section:not([hidden])").getByLabel("Identifier or name").fill("TRACE-BILLET-01");
    await page.getByRole("button",{name:"Search",exact:true}).click();
    await page.getByRole("button",{name:/Billet 01 TRACE-BILLET-01/}).click();
    await expect(page.getByRole("cell",{name:"1150.5",exact:true})).toBeVisible();
    await expect(page.getByRole("cell",{name:"1200.25",exact:true})).toBeVisible();
});
