import { useRef, useState, type FormEvent } from 'react'
import { Alert, Button, Card, Form } from 'react-bootstrap'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { haal } from '@/api/client'

type Instellingen = { email: { aan: boolean; host: string; poort: number; gebruiker: string | null; afzender: string | null; geadresseerde: string | null; tls: boolean; sleutelIngesteld: boolean }; telegram: { aan: boolean; botTokenIngesteld: boolean; chatIdIngesteld: boolean } }
const url = '/api/instellingen/wensen-meldingen'

export default function WensMeldingen() {
  const cache = useQueryClient()
  const form = useRef<HTMLFormElement>(null)
  const q = useQuery({ queryKey: ['wens-meldingen-instellingen'], queryFn: () => haal<Instellingen>(url), retry: false })
  const [fout, zetFout] = useState('')
  const [bericht, zetBericht] = useState('')
  const opslaan = useMutation({ mutationFn: (body: unknown) => haal<void>(url, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }), onSuccess: async () => { form.current?.reset(); await cache.invalidateQueries({ queryKey: ['wens-meldingen-instellingen'] }); zetBericht('Instellingen opgeslagen.'); zetFout('') }, onError: (e: Error) => zetFout(e.message) })
  const testen = async (kanaal: 'email' | 'telegram') => { zetBericht(''); zetFout(''); try { const r = await haal<{ melding: string }>(`${url}/test`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ kanaal }) }); zetBericht(r.melding) } catch (e) { zetFout((e as Error).message) } }
  if (q.isPending) return <p role="status">Meldingsinstellingen laden…</p>
  if (q.isError) return <Alert variant="warning">Meldingsinstellingen laden niet. Alleen beheerders kunnen deze instellingen wijzigen.</Alert>
  const bron = q.data
  const submit = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); const f = new FormData(e.currentTarget); const v = (k: string) => String(f.get(k) ?? '').trim(); opslaan.mutate({ email: { aan: f.has('emailAan'), host: v('host'), poort: Number(v('poort') || 587), gebruiker: v('gebruiker') || null, afzender: v('afzender') || null, geadresseerde: v('geadresseerde') || null, tls: f.has('tls') }, telegram: { aan: f.has('telegramAan') }, smtpWachtwoord: v('smtpWachtwoord') || null, telegramBotToken: v('botToken') || null, telegramChatId: v('chatId') || null, wisSmtpWachtwoord: f.has('wisSmtp'), wisTelegramGegevens: f.has('wisTelegram') }) }
  return <form ref={form} onSubmit={submit} className="d-grid gap-3">
    <p>E-mail en Telegram staan uit totdat je ze inschakelt. Wachtwoorden en tokens worden apart bewaard en niet teruggestuurd.</p>
    {fout && <Alert variant="danger" role="alert">{fout}</Alert>}{bericht && <Alert variant="success" role="status">{bericht}</Alert>}
    <Card><Card.Body><Card.Title>E-mail</Card.Title>
      <Form.Check name="emailAan" type="switch" label="E-mailmeldingen aan" defaultChecked={bron.email.aan} />
      <div className="row g-2 mt-1">{([['host', 'SMTP-host', bron.email.host], ['poort', 'Poort', String(bron.email.poort)], ['gebruiker', 'Gebruikersnaam', bron.email.gebruiker ?? ''], ['afzender', 'Afzender', bron.email.afzender ?? ''], ['geadresseerde', 'Ontvanger', bron.email.geadresseerde ?? '']] as const).map(([naam, label, waarde]) => <label className="col-md-6" key={naam}>{label}<input className="form-control" name={naam} defaultValue={waarde} /></label>)}</div>
      <Form.Check name="tls" type="switch" label="TLS gebruiken" defaultChecked={bron.email.tls} />
      <label className="d-block mt-2">SMTP-wachtwoord<input className="form-control" name="smtpWachtwoord" type="password" autoComplete="new-password" placeholder={bron.email.sleutelIngesteld ? 'Ingesteld; leeg laten om te behouden' : 'Optioneel'} /></label>
      {bron.email.sleutelIngesteld && <Form.Check name="wisSmtp" label="SMTP-wachtwoord wissen" />}
      <Button className="mt-3" variant="outline-primary" type="button" onClick={() => void testen('email')}>Test e-mail</Button>
    </Card.Body></Card>
    <Card><Card.Body><Card.Title>Telegram</Card.Title><Form.Check name="telegramAan" type="switch" label="Telegrammeldingen aan" defaultChecked={bron.telegram.aan} />
      <label className="d-block mt-2">Bot-token<input className="form-control" name="botToken" type="password" autoComplete="new-password" placeholder={bron.telegram.botTokenIngesteld ? 'Ingesteld; leeg laten om te behouden' : 'Bot-token'} /></label>
      <label className="d-block mt-2">Chat-id<input className="form-control" name="chatId" defaultValue="" placeholder={bron.telegram.chatIdIngesteld ? 'Ingesteld; leeg laten om te behouden' : 'Chat-id'} /></label>
      {(bron.telegram.botTokenIngesteld || bron.telegram.chatIdIngesteld) && <Form.Check name="wisTelegram" label="Telegramgegevens wissen" />}
      <Button className="mt-3" variant="outline-primary" type="button" onClick={() => void testen('telegram')}>Test Telegram</Button>
    </Card.Body></Card>
    <Button type="submit" disabled={opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Meldingsinstellingen opslaan'}</Button>
  </form>
}
