// Direct uploads to file storage through pre-signed URLs (CT-005, TS-9).
// The browser sends the bytes straight to the store; the web server only passes the small ticket around.

export function describe(input) {
    const file = input && input.files && input.files[0];
    return file ? { name: file.name, size: file.size, type: file.type || "application/octet-stream" } : null;
}

// Returns the uploaded parts (empty for a single upload). Throws when a request fails.
export async function upload(input, ticket) {
    const file = input.files[0];
    if (ticket.url) {
        const response = await fetch(ticket.url, { method: "PUT", headers: { "Content-Type": ticket.contentType }, body: file });
        if (!response.ok) {
            throw new Error(`Upload failed with status ${response.status}`);
        }
        return [];
    }

    const parts = [];
    for (const part of ticket.parts) {
        const start = (part.partNumber - 1) * ticket.partSizeBytes;
        const response = await fetch(part.url, { method: "PUT", body: file.slice(start, start + ticket.partSizeBytes) });
        if (!response.ok) {
            throw new Error(`Upload of part ${part.partNumber} failed with status ${response.status}`);
        }
        parts.push({ partNumber: part.partNumber, eTag: response.headers.get("ETag") });
    }
    return parts;
}
