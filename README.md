# AI Lead Triage Automation (.NET 8 + Claude)

An automation that reads a business's incoming emails and website form submissions, works out **what each one is and how urgent it is**, pulls out the lead's details, logs everything to a **spreadsheet**, and sends a **Slack alert** for hot leads and urgent customer problems. Each message also gets a ready-to-edit first reply.

Small businesses lose leads because the good enquiries sit in the same inbox as spam, job applications and invoices. This worker sorts the inbox in seconds so the owner only looks at what matters.

## What it does

- **Classifies** every message: `sales_lead`, `support_request`, `billing`, `partnership`, `job_application`, `spam` or `other`.
- **Prioritises** it: high, medium or low (for example, a lead with a budget and a deadline, a site outage or a double charge is high).
- **Extracts** contact name, email, company, phone, budget and timeline, exactly as written. Nothing is guessed.
- **Summarises** what the sender wants in one sentence and **drafts a first reply** for a person to review.
- **Logs** results to `triage.csv` (opens in Excel or Google Sheets) and `triage.json` (for other tools).
- **Alerts** a Slack, Microsoft Teams, Discord, Zapier or Make webhook for high-priority leads and problems.
- **Safe to re-run or schedule.** Processed message ids are remembered, one bad message never stops the rest, and failed ones are retried on the next run.
- **Runs without an API key.** Mock mode uses keyword rules, so you can see the whole flow and run the tests for free.

## How it works

```
samples/inbox/*.json ──► TriagePipeline ──► ClaudeTriageClassifier (structured JSON output)
 (emails, web forms)          │                       │
                              │◄──────── category, priority, contact, budget, summary, reply
                              ├──► output/triage.csv + triage.json
                              └──► WebhookNotifier ──► Slack: "HIGH sales lead from Priya Sharma (Urban Loom)"
```

Claude is called with **structured outputs**: the response must match a JSON schema (fixed category and priority values, every field present), so there is no fragile text parsing. The prompt tells the model to treat the message as data, which protects against emails that try to give it instructions.

In a real deployment the inbox folder is replaced by a source such as a Gmail or Outlook mailbox (Microsoft Graph), a website form webhook or a CRM, and the CSV by Google Sheets, HubSpot or Airtable. The classifier and pipeline stay the same.

## Tech stack

- C# / .NET 8 console worker
- Claude API through the official [Anthropic .NET SDK](https://www.nuget.org/packages/Anthropic) (model `claude-opus-5-5`, structured outputs, low effort for speed, server-side refusal fallback)
- Slack-compatible incoming webhook
- xUnit tests and GitHub Actions CI

## Run it

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```bash
git clone <this repo>
cd ai-lead-triage-automation

# Mock mode (no API key needed)
dotnet run --project src/LeadTriage

# With Claude
export ANTHROPIC_API_KEY=your-key-here          # PowerShell: $env:ANTHROPIC_API_KEY="your-key-here"
export WEBHOOK_URL=https://hooks.slack.com/...   # optional: without it alerts are printed, not sent
dotnet run --project src/LeadTriage

# Keep watching the inbox folder, checking every 30 seconds
dotnet run --project src/LeadTriage -- --watch 30
```

Options: `--input <folder>` (default `samples/inbox`), `--output <folder>` (default `output`), `--watch [seconds]`.

Environment variables: `ANTHROPIC_API_KEY`, `WEBHOOK_URL`, `CLAUDE_MODEL` (default `claude-opus-5-5`), `BUSINESS_CONTEXT` (one line about the business, used to judge what counts as a lead).

Run the tests:

```bash
dotnet test
```

## Sample output

The 8 sample messages in `samples/inbox` are written to a fictional web agency. Console output (mock mode):

```
AI lead triage | mode: mock | alerts: dry run | inbox: samples/inbox
- msg-001  sales_lead       high   Hi, I'm the founder of Urban Loom, a handloom clothing brand.
  [alert, dry run: set WEBHOOK_URL to send]
    :rotating_light: *HIGH sales lead* from Priya Sharma (Urban Loom)
    > Hi, I'm the founder of Urban Loom, a handloom clothing brand.
    Budget: $3,000 to $4,000
    Timeline: within 6 weeks
    Email: priya@urbanloom.example
    Phone: +91 98765 43210
- msg-002  support_request  high   Our website has been down since this morning and clients can't reac...
- msg-003  spam             low    Dear website owner, we guarantee first page SEO ranking in 7 days f...
- msg-004  billing          high   Hello, our card was charged twice for invoice INV-2291 (November ma...
- msg-005  job_application  low    Hi team, I am a final year B.Tech student and would like to apply f...
- msg-006  sales_lead       medium We run two pet grooming salons and are interested in a simple booki...
- msg-007  partnership      medium Hi, I run PixelCraft, a small UI/UX design studio.
- msg-008  support_request  medium Hi, since yesterday I cannot log in to the admin panel of our baker...
Done: 8 triaged, 3 alerts, 0 failed.
```

The spreadsheet (`samples/example-output/triage.csv`, some columns):

| Message | Category | Priority | Contact | Company | Budget | Timeline |
|---|---|---|---|---|---|---|
| msg-001 | sales_lead | high | Priya Sharma | Urban Loom | $3,000 to $4,000 | within 6 weeks |
| msg-002 | support_request | high | Mark Chen | | | |
| msg-003 | spam | low | Top SEO Experts | | | |
| msg-004 | billing | high | Anita Desai | | | |
| msg-005 | job_application | low | Rahul Verma | | | |
| msg-006 | sales_lead | medium | Sofia Martinez | | | |
| msg-007 | partnership | medium | David Okafor | | | |
| msg-008 | support_request | medium | Lena Fischer | | | |

With an API key, Claude writes the summaries and replies itself and handles messages that keyword rules miss, such as a lead that never says "quote" or a polite complaint with no trigger words.

## Input format

Each message is one JSON file:

```json
{
  "id": "msg-001",
  "channel": "web_form",
  "from_name": "Priya Sharma",
  "from_email": "priya@urbanloom.example",
  "subject": "Quote for a Shopify store",
  "body": "Hi, I'm the founder of Urban Loom ...",
  "received_at": "2026-12-08T09:14:00+05:30"
}
```

## Project structure

```
src/LeadTriage/
  Program.cs                        Command line, mode selection, watch loop
  TriagePipeline.cs                 Read inbox, classify, write results, alert
  Triage/ClaudeTriageClassifier.cs  Claude with a JSON schema
  Triage/MockTriageClassifier.cs    Free offline rules
  Output/CsvLeadWriter.cs           Excel-friendly CSV (quoting, formula-injection guard)
  Output/WebhookNotifier.cs         Slack-style alerts
samples/inbox/                      8 example emails and form submissions
samples/example-output/             What a run produces
tests/LeadTriage.Tests/             Classifier, CSV and pipeline tests
```
