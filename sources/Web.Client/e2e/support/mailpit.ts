import { expect, type APIRequestContext } from '@playwright/test'

const MAILPIT = process.env.MAILPIT_URL ?? 'http://localhost:8025'

interface MailSummary {
  ID: string
  Subject: string
}

/** Wartet auf die neueste Mail an `to` (optional mit Betreff-Teil) und liefert den ersten Link mit `pathPart`. */
export async function linkFromMail(request: APIRequestContext, to: string, pathPart: string, subjectPart?: string) {
  let link: string | undefined

  await expect
    .poll(
      async () => {
        const search = await request.get(`${MAILPIT}/api/v1/search`, { params: { query: `to:"${to}"`, limit: '10' } })
        if (!search.ok()) return undefined
        const { messages } = (await search.json()) as { messages: MailSummary[] }
        const mail = messages.find((m) => !subjectPart || m.Subject.includes(subjectPart))
        if (!mail) return undefined

        const message = await request.get(`${MAILPIT}/api/v1/message/${mail.ID}`)
        const { HTML, Text } = (await message.json()) as { HTML: string; Text: string }
        const body = `${Text}\n${HTML}`.replaceAll('&amp;', '&')
        link = body.match(new RegExp(`https?://[^\\s"'<>]*${pathPart}[^\\s"'<>]*`))?.[0]
        return link
      },
      { message: `Mail an ${to} mit Link "${pathPart}"`, timeout: 20_000 },
    )
    .toBeTruthy()

  // Links zeigen auf die konfigurierte Client-Adresse – für die Tests auf die baseURL umbiegen.
  const url = new URL(link!)
  return `${url.pathname}${url.search}`
}
