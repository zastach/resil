export function rotationMatrix(
  turns: number,
  w: number,
  h: number,
): [number, number, number, number, number, number] {
  switch (turns) {
    case 1:
      return [0, 1, -1, 0, h, 0];
    case 2:
      return [-1, 0, 0, -1, w, h];
    case 3:
      return [0, -1, 1, 0, 0, w];
    default:
      return [1, 0, 0, 1, 0, 0];
  }
}

// Always start from the original so repeated turns never compound compression.
export async function rotateImage(file: File, turns: number) {
  if (!turns) return file;
  const image = await createImageBitmap(file);
  try {
    const canvas = document.createElement('canvas');
    const { width: w, height: h } = image;
    canvas.width = turns % 2 ? h : w;
    canvas.height = turns % 2 ? w : h;
    const ctx = canvas.getContext('2d');
    if (!ctx) throw Error('Cannot rotate this image in this browser.');
    ctx.setTransform(...rotationMatrix(turns, w, h));
    ctx.drawImage(image, 0, 0);
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/png'));
    if (!blob) throw Error('Unable to rotate this image. Try a smaller file.');
    return new File([blob], file.name.replace(/\.[^.]+$/, '') + '.png', { type: blob.type });
  } finally {
    image.close();
  }
}
