import { spawn } from 'node:child_process';

// The editor sends mono signed 16-bit little-endian PCM at 24 kHz. A fixed input
// format keeps ffmpeg away from playlists, URLs, and arbitrary container probes.
export async function encodeCassette(pcm: Buffer): Promise<Buffer> {
  if (!pcm.length || pcm.length > 1440000 || pcm.length % 2) throw Error('Invalid PCM length');
  return new Promise((resolve, reject) => {
    const proc = spawn(
      'ffmpeg',
      [
        '-nostdin',
        '-v',
        'error',
        '-protocol_whitelist',
        'pipe',
        '-f',
        's16le',
        '-ar',
        '24000',
        '-ac',
        '1',
        '-i',
        'pipe:0',
        '-c:a',
        'libvorbis',
        '-q:a',
        '4',
        '-f',
        'ogg',
        'pipe:1',
      ],
      { stdio: ['pipe', 'pipe', 'ignore'] },
    );
    const chunks: Buffer[] = [];
    let size = 0;
    const timer = setTimeout(() => proc.kill('SIGKILL'), 12000);
    proc.once('error', (err) => {
      clearTimeout(timer);
      reject(err);
    });
    proc.stdout.on('data', (b: Buffer) => {
      size += b.length;
      if (size > 1500000) proc.kill('SIGKILL');
      else chunks.push(b);
    });
    proc.once('close', (code) => {
      clearTimeout(timer);
      if (code !== 0 || !size || size > 1500000) reject(Error('Cassette conversion failed'));
      else resolve(Buffer.concat(chunks));
    });
    proc.stdin.on('error', () => {});
    proc.stdin.end(pcm);
  });
}
