import { decodeCsv } from "./csv-sample.mjs";
import { collectCsvValues } from "./csv-values.mjs";

self.onmessage = async ({data:file}) => {
    try {
        const values = collectCsvValues(decodeCsv(await file.arrayBuffer()));
        self.postMessage({values});
    } catch (error) {
        self.postMessage({error:error.message});
    }
};
