import { mkdir } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import ExcelJS from 'exceljs';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const fixturesDir = path.resolve(__dirname, '../fixtures');

async function buildClientsWorkbook(rows) {
  const workbook = new ExcelJS.Workbook();
  const sheet = workbook.addWorksheet('Clients');
  sheet.addRow([
    'name',
    'type',
    'phone',
    'contactPerson',
    'telegram',
    'whatsApp',
    'email',
    'address',
    'tin',
    'creditLimit',
    'notes',
  ]);

  for (const row of rows) {
    sheet.addRow([
      row.name,
      row.type,
      row.phone,
      row.contactPerson ?? '',
      row.telegram ?? '',
      row.whatsApp ?? '',
      row.email ?? '',
      row.address ?? '',
      row.tin ?? '',
      row.creditLimit ?? '',
      row.notes ?? '',
    ]);
  }

  return workbook;
}

async function buildOpeningStockWorkbook(rows) {
  const workbook = new ExcelJS.Workbook();
  const sheet = workbook.addWorksheet('OpeningStock');
  sheet.addRow(['itemCode', 'locationCode', 'quantity', 'unitCost']);

  for (const row of rows) {
    sheet.addRow([row.itemCode, row.locationCode, row.quantity, row.unitCost]);
  }

  return workbook;
}

async function main() {
  await mkdir(fixturesDir, { recursive: true });

  const validClients = Array.from({ length: 20 }, (_, i) => {
    const n = i + 1;
    const suffix = String(n).padStart(2, '0');
    return {
      name: `Imported Client ${suffix}`,
      type: n % 2 === 0 ? 'company' : 'individual',
      phone: `09220000${suffix}`,
      contactPerson: `Contact ${suffix}`,
      email: `client${suffix}@example.com`,
      address: `Bole Subcity, Addis Ababa ${suffix}`,
      creditLimit: n % 3 === 0 ? 50000 : 0,
      notes: 'P13 E2E fixture client',
    };
  });

  const validClientsWb = await buildClientsWorkbook(validClients);
  await validClientsWb.xlsx.writeFile(path.join(fixturesDir, 'clients.xlsx'));

  const invalidClients = validClients.map((client, idx) => (
    idx === 2 ? { ...client, phone: '12345' } : client
  ));
  const invalidClientsWb = await buildClientsWorkbook(invalidClients);
  await invalidClientsWb.xlsx.writeFile(path.join(fixturesDir, 'clients-invalid.xlsx'));

  const openingStockRows = [
    { itemCode: 'PAPER-A4-80', locationCode: 'STORE_2F', quantity: 500, unitCost: 11.5 },
    { itemCode: 'FABRIC-COTTON', locationCode: 'STORE_6F', quantity: 120, unitCost: 340 },
  ];
  const openingStockWb = await buildOpeningStockWorkbook(openingStockRows);
  await openingStockWb.xlsx.writeFile(path.join(fixturesDir, 'opening-stock.xlsx'));

  console.log(`Generated fixtures in ${fixturesDir}`);
}

main().catch((error) => {
  console.error(error);
  process.exit(1);
});
