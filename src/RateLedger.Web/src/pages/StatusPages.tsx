import { Link } from 'react-router-dom';
import { Button, Card, EmptyState } from '../components/ui';

export function UnlinkedAccountPage({ onLogout }: { onLogout: () => void }) {
  return (
    <div className="flex min-h-screen items-center justify-center bg-ground p-4">
      <Card className="w-full max-w-md">
        <EmptyState
          title="Nalog nije povezan sa korisničkim profilom"
          description="Vaš nalog za prijavu postoji, ali još nije povezan sa profilom u aplikaciji. Obratite se administratoru."
          action={<Button variant="secondary" onClick={onLogout}>Odjava</Button>}
        />
      </Card>
    </div>
  );
}

export function NoAccessPage({ fallbackPath }: { fallbackPath: string }) {
  return (
    <Card>
      <EmptyState
        title="Nemate pristup ovom ekranu"
        description="Vaš nalog nema potrebnu permisiju za pregled ovog sadržaja."
        action={
          <Link to={fallbackPath}>
            <Button variant="primary">Vrati se na početak</Button>
          </Link>
        }
      />
    </Card>
  );
}

export function NotFoundPage({ fallbackPath }: { fallbackPath: string }) {
  return (
    <Card>
      <EmptyState
        title="Stranica ne postoji"
        description="Tražena adresa nije pronađena u aplikaciji."
        action={
          <Link to={fallbackPath}>
            <Button variant="primary">Nazad na aplikaciju</Button>
          </Link>
        }
      />
    </Card>
  );
}
