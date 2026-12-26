export const P = {
  TenantsAssignedRead: 'tenants.assigned.read',
  TenantsAllRead: 'tenants.all.read',
  TenantsAssignedWrite: 'tenants.assigned.write',
  TenantsAllWrite: 'tenants.all.write',

  RatesAllRead: 'rates.all.read',
  RatesAllWrite: 'rates.all.write',

  InterestAssignedRead: 'interest.assigned.read',
  InterestAssignedWrite: 'interest.assigned.write',
  InterestAssignedExport: 'interest.assigned.export',

  LoansAssignedRead: 'loans.assigned.read',
  LoansAssignedWrite: 'loans.assigned.write',
  LoansAssignedExport: 'loans.assigned.export',

  UsersAllManage: 'users.all.manage',
  RolesAllManage: 'roles.all.manage',
  AuditAllRead: 'audit.all.read',

  McpUse: 'mcp.use',
} as const;

export type Permission = (typeof P)[keyof typeof P];

export function hasPermission(userPerms: readonly string[] | undefined, perm: Permission): boolean {
  return !!userPerms?.includes(perm);
}

export function hasAnyPermission(userPerms: readonly string[] | undefined, perms: readonly Permission[]): boolean {
  if (!userPerms || perms.length === 0) return false;
  return perms.some((p) => userPerms.includes(p));
}
