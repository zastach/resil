import editor from './cinematic.html?raw';

export function Component() {
  return <iframe title='Cinematic Studio' srcDoc={editor} style={{ width: '100%', height: 'calc(100vh - 80px)', border: 0 }} />;
}
