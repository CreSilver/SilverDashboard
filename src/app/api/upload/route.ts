// src/app/api/upload/route.ts
import { NextResponse } from 'next/server';
import fs from 'fs';
import path from 'path';

const getExeDirectory = (): string => {
  if (process.env.PORTABLE_EXECUTABLE_DIR) {
    return process.env.PORTABLE_EXECUTABLE_DIR;
  }
  if (process.env.ELECTRON_EXEC_DIR) {
    return process.env.ELECTRON_EXEC_DIR;
  }
  return process.cwd();
};

export async function POST(request: Request) {
  try {
    const formData = await request.formData();
    const file = formData.get('file') as File;

    if (!file) {
      return NextResponse.json({ error: 'Žádný soubor nebyl odeslán.' }, { status: 400 });
    }

    const bytes = await file.arrayBuffer();
    const buffer = Buffer.from(bytes);

    // Složka pro nahrávané soubory vedle binárky
    const uploadDir = path.join(getExeDirectory(), 'data', 'uploads');
    
    if (!fs.existsSync(uploadDir)) {
      fs.mkdirSync(uploadDir, { recursive: true });
    }

    const safeName = file.name.replace(/[^a-zA-Z0-9.-]/g, '_');
    const filename = `${Date.now()}-${safeName}`;
    const filePath = path.join(uploadDir, filename);

    fs.writeFileSync(filePath, buffer);

    return NextResponse.json({ imageUrl: `/api/files/${filename}` }, { status: 200 });
  } catch (error) {
    console.error('Chyba při nahrávání obrázku na disk:', error);
    return NextResponse.json({ error: 'Nepodařilo se uložit obrázek.' }, { status: 500 });
  }
}