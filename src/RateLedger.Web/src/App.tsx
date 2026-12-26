import { useEffect, useState } from 'react';
import { Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError, apiFetch, CurrentUser, registerSessionExpiredHandler } from './lib/api';
import { hasAnyPermission, hasPermission, P } from './lib/permissions';
import { getVisibleNavItems, Layout } from './components/Layout';
import { Spinner } from './components/ui';
import { LoginPage } from './pages/LoginPage';
import { ChangePasswordPage } from './pages/ChangePasswordPage';
import { NoAccessPage, NotFoundPage, UnlinkedAccountPage } from './pages/StatusPages';
import { InterestCasesPage } from './pages/InterestCasesPage';
import { InterestRatesPage } from './pages/InterestRatesPage';
import { LoanPlannerPage } from './pages/LoanPlannerPage';
import { LoanComparisonPage } from './pages/LoanComparisonPage';
import { TenantsPage } from './pages/TenantsPage';
import { UsersAndRolesPage } from './pages/UsersAndRolesPage';
import { AuditLogPage } from './pages/AuditLogPage';
import { McpAccessPage } from './pages/McpAccessPage';
import { McpCallsPage } from './pages/McpCallsPage';
import { HelpPage } from './pages/HelpPage';
import { DesignPreviewPage } from './pages/DesignPreviewPage';

export function App() {
  const queryClient = useQueryClient();
  const location = useLocation();
  const navigate = useNavigate();
  const [sessionExpired, setSessionExpired] = useState(false);

  const meQuery = useQuery<CurrentUser | null>({
    queryKey: ['auth-me'],
    queryFn: async () => {
      try {
        return await apiFetch<CurrentUser>('/api/v1/auth/me');
      } catch (err) {
        if (err instanceof ApiError && err.status === 401) return null;
        throw err;
      }
    },
    staleTime: 60_000,
    retry: false,
  });

  useEffect(() => {
    registerSessionExpiredHandler(() => {
      setSessionExpired(true);
      queryClient.clear();
      queryClient.setQueryData(['auth-me'], null);
    });
  }, [queryClient]);

  const handleLogout = async () => {
    try {
      await apiFetch('/api/v1/auth/logout', { method: 'POST' });
    } catch {
      // ignoriši
    }
    setSessionExpired(false);
    queryClient.clear();
    queryClient.setQueryData(['auth-me'], null);
    navigate('/');
  };

  if (meQuery.isLoading) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-ground">
        <Spinner />
      </div>
    );
  }

  const user = meQuery.data;

  if (!user) {
    return (
      <LoginPage
        sessionExpired={sessionExpired}
        onLoggedIn={(loggedIn) => {
          setSessionExpired(false);
          queryClient.setQueryData(['auth-me'], loggedIn);
          if (location.pathname === '/prijava') navigate('/');
        }}
      />
    );
  }

  if (!user.isLinkedToProfile) {
    return <UnlinkedAccountPage onLogout={handleLogout} />;
  }

  if (user.mustChangePassword) {
    return (
      <ChangePasswordPage
        mandatory
        onLogout={handleLogout}
        onChanged={() => queryClient.invalidateQueries({ queryKey: ['auth-me'] })}
      />
    );
  }

  const visibleItems = getVisibleNavItems(user);
  const firstPath = visibleItems[0]?.path ?? '/promjena-lozinke';

  return (
    <Layout user={user} onLogout={handleLogout}>
      <Routes>
        <Route path="/" element={<Navigate to={firstPath} replace />} />
        <Route path="/prijava" element={<Navigate to={firstPath} replace />} />

        <Route
          path="/kamatni-list"
          element={
            hasPermission(user.permissions, P.InterestAssignedRead) ? (
              <InterestCasesPage user={user} />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route
          path="/kamatne-stope"
          element={
            hasPermission(user.permissions, P.RatesAllRead) ? (
              <InterestRatesPage user={user} />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route
          path="/planer-kredita"
          element={
            hasPermission(user.permissions, P.LoansAssignedRead) ? (
              <LoanPlannerPage user={user} />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route
          path="/poredjenje-ponuda"
          element={
            hasPermission(user.permissions, P.LoansAssignedRead) ? (
              <LoanComparisonPage />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route
          path="/firme"
          element={
            hasAnyPermission(user.permissions, [P.TenantsAssignedRead, P.TenantsAllRead]) ? (
              <TenantsPage user={user} />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route
          path="/korisnici"
          element={
            hasAnyPermission(user.permissions, [P.UsersAllManage, P.RolesAllManage]) ? (
              <UsersAndRolesPage user={user} />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route
          path="/revizija"
          element={
            hasPermission(user.permissions, P.AuditAllRead) ? (
              <AuditLogPage />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route
          path="/mcp-log"
          element={
            hasPermission(user.permissions, P.AuditAllRead) ? (
              <McpCallsPage />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route
          path="/pristup-iz-chata"
          element={
            hasPermission(user.permissions, P.McpUse) ? (
              <McpAccessPage />
            ) : (
              <NoAccessPage fallbackPath={firstPath} />
            )
          }
        />

        <Route path="/uputstvo" element={<HelpPage />} />
        <Route
          path="/promjena-lozinke"
          element={
            <ChangePasswordPage
              onChanged={() => queryClient.invalidateQueries({ queryKey: ['auth-me'] })}
            />
          }
        />
        {import.meta.env.DEV && <Route path="/dizajn" element={<DesignPreviewPage />} />}
        <Route path="*" element={<NotFoundPage fallbackPath={firstPath} />} />
      </Routes>
    </Layout>
  );
}
