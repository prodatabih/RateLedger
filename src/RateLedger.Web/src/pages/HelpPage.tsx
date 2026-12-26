import { Card, CardHeader } from '../components/ui';

export function HelpPage() {
  return (
    <div className="flex flex-col gap-4">
      <div>
        <h1 className="text-xl font-semibold text-ink">Uputstvo za rad</h1>
        <p className="text-sm text-ink-soft">Brzi vodič kroz module Kamatni list i Planer kredita.</p>
      </div>

      <Card>
        <CardHeader title="1. Kamatni list (Obračun zatezne i ugovorne kamate)" />
        <div className="space-y-2 p-4 text-sm text-ink-soft">
          <p>
            Otvorite <strong className="text-ink">Kamate → Kamatni list</strong> i kreirajte novi predmet za dužnika/partnera.
            Odaberite režim stope: zakonsku stopu za <strong className="text-ink">FBiH</strong>, <strong className="text-ink">RS</strong>,{' '}
            <strong className="text-ink">Brčko distrikt</strong> ili <strong className="text-ink">Ugovornu fiksnu stopu</strong>.
          </p>
          <p>
            Unesite račune (sa datumom izdavanja i dospijeća) i izvršene uplate ručno ili jednim klikom kroz{' '}
            <strong className="text-ink">Uvoz Excel/CSV</strong> (preuzmite gotov Excel šablon). Možete birati redoslijed
            namirenja (FIFO glavnica ili ZOO čl. 313: troškovi → kamata → glavnica) te ograničenje kamate na iznos glavnice (čl. 3. Zakona FBiH).
          </p>
          <p>
            Gotov kamatni list možete preuzeti kao <strong className="text-ink">PDF dokument</strong> spreman za opomenu ili sud, ili kao{' '}
            <strong className="text-ink">Excel fajl</strong>.
          </p>
        </div>
      </Card>

      <Card>
        <CardHeader title="2. Planer kredita, EKS i obrnuti izračun" />
        <div className="space-y-2 p-4 text-sm text-ink-soft">
          <p>
            U modulu <strong className="text-ink">Krediti → Planer kredita i EKS</strong> unesite iznos kredita, rok otplate,
            nominalnu stopu (NKS) i sve prateće troškove banke: naknadu za obradu (% ili fiksno, unaprijed ili u glavnici),
            mjesečno vođenje računa, jednokratne troškove (mjenice, procjena, hipoteka) i osiguranje.
          </p>
          <p>
            Aplikacija deterministički izračunava stvarni <strong className="text-ink">EKS</strong> po XIRR metodologiji (FBA/ABRS) i upoređuje ga sa EKS-om
            koji je banka navela u ponudi.
          </p>
          <p>
            Ako vam je banka dala samo <strong className="text-ink">EKS</strong> ili <strong className="text-ink">mjesečnu ratu</strong>,
            kliknite <strong className="text-ink">Obrnuti izračun (iz EKS / rate)</strong> da pronađete tačnu nominalnu kamatnu stopu (NKS).
            Sačuvajte više ponuda različitih banaka i uporedite ih u <strong className="text-ink">Krediti → Uporedni pregled ponuda</strong>.
          </p>
        </div>
      </Card>
    </div>
  );
}
