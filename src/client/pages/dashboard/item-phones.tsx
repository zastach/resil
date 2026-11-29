import { useEffect, useState } from 'react';
import { Alert, Button, Card, Group, Stack, Text, TextInput, Title } from '@mantine/core';

type Kind = 'desk' | 'mobile';
type Phone = { kind: Kind; number: number; token?: string; listing: string | null };
const api = '/api/item-studio/phones';
async function request(path = '', method = 'GET', body?: unknown) {
  const response = await fetch(api + path, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  if (!response.ok)
    throw new Error(
      (await response.json().catch(() => ({}))).error || 'Unable to update phone reservations.',
    );
  if (response.status !== 204) return response.json();
}
export default function Phones() {
  const [phones, setPhones] = useState<Phone[]>([]);
  const [directory, setDirectory] = useState<Phone[]>([]);
  const [offers, setOffers] = useState<{ kind: Kind; numbers: number[] } | null>(null);
  const [listing, setListing] = useState({ desk: '', mobile: '' });
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(true);
  async function refresh() {
    const [own, entries] = (await Promise.all([request(), request('/directory')])) as [Phone[], Phone[]];
    setPhones(own);
    setDirectory(entries);
    setListing({
      desk: own.find((p) => p.kind === 'desk')?.listing ?? '',
      mobile: own.find((p) => p.kind === 'mobile')?.listing ?? '',
    });
  }
  async function act(fn: () => Promise<void>) {
    setBusy(true);
    setError('');
    try {
      await fn();
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  useEffect(() => {
    const initialLoad = window.setTimeout(() => void act(refresh), 0);
    return () => window.clearTimeout(initialLoad);
  }, []);
  return (
    <Stack>
      <Title order={3}>Phone reservations</Title>
      {error && <Alert color='red'>{error}</Alert>}
      {(['desk', 'mobile'] as const).map((kind) => {
        const phone = phones.find((p) => p.kind === kind);
        return (
          <Card withBorder key={kind}>
            <Stack>
              <Title order={4}>{kind === 'desk' ? 'Home or business' : 'Mobile'}</Title>
              {phone ? (
                <>
                  <Text>{phone.number}</Text>
                  <Text>
                    Claim this wipe’s device with <code>/phone redeem {phone.token}</code>. To assign a
                    number, use <code>/phone set {kind === 'desk' ? 'home' : 'mobile'}</code>.
                  </Text>
                  {phone.listing && (
                    <Button
                      variant='light'
                      disabled={busy}
                      onClick={() => {
                        if (window.confirm('Send your published listing to the server Discord?'))
                          void act(async () => {
                            await request('/announce', 'POST', phone);
                          });
                      }}
                    >
                      Announce in Discord
                    </Button>
                  )}
                  <TextInput
                    label='Yellow Pages listing'
                    maxLength={64}
                    value={listing[kind]}
                    onChange={(e) => setListing({ ...listing, [kind]: e.currentTarget.value })}
                  />
                  <Group>
                    <Button
                      disabled={busy}
                      onClick={() =>
                        act(async () => {
                          await request('/listing', 'POST', {
                            ...phone,
                            listing: listing[kind].trim() || null,
                          });
                          await refresh();
                        })
                      }
                    >
                      {listing[kind].trim() ? 'Publish listing' : 'Remove listing'}
                    </Button>
                    <Button
                      color='red'
                      variant='light'
                      disabled={busy}
                      onClick={() => {
                        if (window.confirm('Release ' + phone.number + ' and remove its listing?'))
                          void act(async () => {
                            await request('', 'DELETE', phone);
                            setOffers(null);
                            await refresh();
                          });
                      }}
                    >
                      Release number
                    </Button>
                  </Group>
                </>
              ) : (
                <>
                  <Button
                    disabled={busy}
                    onClick={() =>
                      act(async () => {
                        const result = await request('/offers', 'POST', { kind });
                        setOffers({ kind, numbers: result.numbers });
                      })
                    }
                  >
                    Choose a free number
                  </Button>
                  {offers?.kind === kind && (
                    <Group>
                      {offers.numbers.map((number) => (
                        <Button
                          key={number}
                          disabled={busy}
                          variant='light'
                          onClick={() =>
                            act(async () => {
                              await request('', 'POST', { kind, number });
                              setOffers(null);
                              await refresh();
                            })
                          }
                        >
                          {number}
                        </Button>
                      ))}
                    </Group>
                  )}
                </>
              )}
            </Stack>
          </Card>
        );
      })}
      <Title order={3}>Yellow Pages</Title>
      {directory.length ? (
        directory.map((p) => (
          <Text key={p.number}>
            {p.listing} · {p.number}
          </Text>
        ))
      ) : (
        <Text>No published listings.</Text>
      )}
    </Stack>
  );
}
