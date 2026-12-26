# RateLedger — Kamatni list i planer kredita

Multi-tenant poslovna web aplikacija za obračun kamatnih listova (zakonske i ugovorne zatezne kamate za FBiH, RS i Brčko distrikt) i planiranje kredita (stvarni EKS, troškovi obrade, obrnuti izračun iz EKS-a/rate, vanredne uplate, stres-test i poređenje ponuda banaka).

Izrađena istim tehnološkim stekom i vizuelnim standardom (`docs/SKILL.md` — `skill-neapp`) kao **Finansijsko izvještavanje (`FinIzv`)**:

- **Backend:** ASP.NET Core **8.0 LTS** (`net8.0`), EF Core 8, ASP.NET Core Identity, PostgreSQL 16 sa nativnim Row-Level Security (RLS) politikama, Stateless Streamable HTTP MCP server (`/mcp`).
- **Frontend:** React 19, TypeScript, Vite 6, Tailwind CSS 4, TanStack Query 5, React Router 7, `date-fns` 4 (ugrađen u isti proces pod `src/RateLedger.Api/wwwroot`).
- **Izvoz i uvoz:** QuestPDF (PDF kamatni list i otplatni plan), ClosedXML (Excel izvoz + Excel/CSV uvoz računa i uplata), MailKit (SMTP reset lozinke).
- **Standard:** Deterministička finansijska matematika na backendu + automatski CI test MCP pariteta.

---

## Funkcionalnosti

### 1. Kamatni list
- Vođenje predmeta kamatnih listova po firmama i partnerima/dužnicima.
- Ugrađen i uredljiv šifarnik zakonskih kamatnih stopa za **FBiH**, **RS** i **Brčko distrikt**, plus **ugovorna fiksna stopa**.
- Proporcionalni (prosti) i konformni (složeni) metod, `Actual/365-366`, `Actual/365` i `Actual/360`.
- Redoslijed zatvaranja uplata: **Prvo glavnica (FIFO)**, **ZOO čl. 313 (troškovi → kamata → glavnica)** ili **vezani račun**.
- Opciono zakonsko ograničenje kamate na iznos glavnice (čl. 3. Zakona FBiH).
- Ručni unos ili masovni **Excel/CSV uvoz** računa, uplata i troškova (uz gotov Excel šablon).
- Izvoz u **PDF** i **Excel**, plus štampa.

### 2. Planer kredita i EKS
- Anuitetna (jednaki anuiteti) i linearna (jednake glavnice) otplata.
- Tačan proračun **EKS-a (XIRR po metodologiji FBA/ABRS)** uključujući sve naknade: obradu (% i fiksno, unaprijed ili u glavnici), mjesečno vođenje računa, jednokratne troškove (mjenice, procjena, hipoteka), osiguranje, grejs period i interkalarnu kamatu.
- **Obrnuti izračun iz EKS-a ili mjesečne rate:** kada banka navede EKS ili ratu, aplikacija pronalazi tačnu nominalnu kamatnu stopu (NKS).
- Vanredne / prijevremene uplate (skraćivanje roka ili smanjenje rate uz prikaz uštede kamate), višefazne kamatne stope i stres-test (+1 / +2 / +3 p.p.).
- **Uporedni pregled ponuda banaka** sa automatskom preporukom najpovoljnije ponude.
- Izvoz kompletnog otplatnog plana u **PDF** i **Excel**.

---

## Lokalno pokretanje

### 1. PostgreSQL 16 (Docker)
```bash
docker compose up -d
```

### 2. Build i pokretanje aplikacije
```bash
dotnet run --project src/RateLedger.Api/RateLedger.Api.csproj
```
Aplikacija automatski izvršava EF Core migracije, kreira PostgreSQL RLS politike, učitava zakonske kamatne stope BiH, uloge i razvojni nalog:
- **URL:** `http://localhost:5080`
- **E-mail:** `admin@servis.local`
- **Lozinka:** `Admin123!`

### 3. Testovi
```bash
dotnet test RateLedger.sln
```

---

## Produkcija (Contabo / BizTools.ba — Faza 2)
Produkcijski Docker stack (`Dockerfile` + `docker-compose.prod.yml`) spreman je za eksterno umrežavanje preko `web_proxy` i Caddy reverse proxy-ja (bez izlaganja portova na hostu), sa `/health` i `/api/v1/health` rutama.
