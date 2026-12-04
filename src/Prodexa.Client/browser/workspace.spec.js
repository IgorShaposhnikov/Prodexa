import { test, expect } from "@playwright/test";

test("original import workflow runs through Svelte and the Aspire API", async ({ page }) => {
    const id = "ui-" + Date.now();
    await page.goto("/");
    await expect(page.getByRole("heading", { name: "Stored data" })).toBeVisible();
    await page.getByRole("button", { name: "Data import", exact: true }).click();
    await expect(page.getByRole("heading", { name: "CSV import", exact: true })).toBeVisible();
    await expect(page.getByText("API connected")).toBeVisible();
    const transfer = await page.evaluateHandle(({ id }) => {
        const data = new DataTransfer();
        data.items.add(new File(["machine_id\n" + id + "\n"], id + ".csv", { type: "text/csv" }));
        return data;
    }, { id });
    const zone = page.getByRole("region", { name: "CSV file drop area" });
    await zone.dispatchEvent("dragenter", { dataTransfer: transfer });
    await expect(zone).toHaveClass(/dragging/);
    await zone.dispatchEvent("dragover", { dataTransfer: transfer });
    await zone.dispatchEvent("drop", { dataTransfer: transfer });
    await transfer.dispose();
    await expect(page.getByText("1 columns · 1 sample rows · not uploaded")).toBeVisible();
    await page.locator("#profile-id").fill(id);
    await page.locator("#profile-name").fill("Browser smoke");
    await page.locator("#source-system").fill(id);
    await page.locator("#target").selectOption("Equipment");
    await page.locator('[data-field="id"] .mode').selectOption("column");
    await page.locator('[data-field="id"] .source-column').selectOption("machine_id");
    await page.locator("#preview").click();
    await expect(page.getByRole("heading", { name: "Converted preview" })).toBeVisible();
    await page.locator("#save").click();
    await expect(page.getByText("Profile saved. No CSV records have been imported.")).toBeVisible();
    await page.locator("#import").click();
    await expect(page.getByRole("heading", { name: "Import result" })).toBeVisible();
    await expect(page.getByText("Import completed.")).toBeVisible();
    await page.locator("#import").click();
    await expect(page.getByText("Import completed.")).toBeVisible();
    await expect(page.locator(".metric").filter({ hasText: "Unchanged / skipped" }).locator("strong")).toHaveText("1");
    await page.getByRole("button", { name: "Objects & graph" }).click();
    await expect(page.getByRole("heading", { name: "Objects & graph" })).toBeVisible();
    await page.getByRole("button", { name: "Data import" }).click();
    await expect(page.locator("#profile-id")).toHaveValue(id);
    await page.getByRole("button", { name: "Overview", exact: true }).click();
    const source = page.getByRole("navigation", { name: "Source systems" }).getByRole("button", { name: new RegExp(id) });
    await expect(source).toBeVisible();
    await source.click();
    await expect(page.getByRole("heading", { name: "Records by type" })).toBeVisible();
    await expect(page.getByRole("cell", { name: "Equipment", exact: true })).toBeVisible();
});

test("PIADE format from the intermediate defense is recognized and imported", async ({ page }) => {
    const dataset = "piade-browser-" + Date.now();
    await page.goto("/");
    await page.getByRole("button", { name: "Data import", exact: true }).click();
    await expect(page.getByText("API connected")).toBeVisible();
    await page.locator("#file").setInputFiles({
        name: "raw_data.csv",
        mimeType: "text/csv",
        buffer: Buffer.from("interval_start,equipment_ID,alarm,type,start,end,elapsed,pi,po,speed\n2020-01-01 11:21:28.907000+00:00,s_1,A_000,scheduled_downtime,1577877688.907,1577877751.957,63050,59916598,59517799,0\n2020-01-01 11:22:31.957000+00:00,s_1,A_000,idle,1577877751.957,1577877782.7970002,30840,59916598,59517799,0\n2020-01-01 14:18:44.317000+00:00,s_1,A_065,downtime,1577888324.3170002,1577888562.167,237850,59917286,59518470,0\n")
    });
    await expect(page.getByText("PIADE-compatible CSV")).toBeVisible();
    await expect(page.getByText("10 columns · 3 sample rows · not uploaded")).toBeVisible();
    await page.locator("#dataset").fill(dataset);
    await page.getByRole("button", { name: "1. Equipment" }).click();
    await page.locator("#profile-id").fill(dataset + "-equipment");
    await page.locator("#source-system").fill(dataset);
    await page.locator("#preview").click();
    await expect(page.getByRole("heading", { name: "Converted preview" })).toBeVisible();
    await page.locator("#save").click();
    await expect(page.getByText("Profile saved. No CSV records have been imported.")).toBeVisible();
    await page.locator("#import").click();
    await expect(page.getByText("Import completed.")).toBeVisible();
    await page.getByRole("button", { name: "2. Downtime" }).click();
    await page.locator("#profile-id").fill(dataset + "-downtime");
    await page.locator("#source-system").fill(dataset);
    await page.locator("#preview").click();
    await expect(page.getByRole("heading", { name: "Converted preview" })).toBeVisible();
    await expect(page.locator(".metric").filter({ hasText: "Filtered" }).locator("strong")).toHaveText("1");
    await page.locator("#save").click();
    await expect(page.getByText("Profile saved. No CSV records have been imported.")).toBeVisible();
    await page.locator("#import").click();
    await expect(page.getByText("Import completed.")).toBeVisible();
    await expect(page.locator(".metric").filter({ hasText: "Imported" }).locator("strong")).toHaveText("2");
    await page.locator("#import").click();
    await expect(page.locator(".metric").filter({ hasText: "Unchanged / skipped" }).locator("strong")).toHaveText("2");
    await page.getByRole("button", { name: "Analytics", exact: true }).click();
    await page.getByLabel("Equipment ID").fill("s_1");
    await page.getByLabel("Period start (UTC)").fill("2020-01-01T00:00");
    await page.getByLabel("Period end (UTC)").fill("2020-01-02T00:00");
    await page.getByRole("button", { name: "Run report" }).click();
    await expect(page.getByRole("heading", { name: "Report result" })).toBeVisible();
});
