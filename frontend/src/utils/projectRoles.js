export const PROJECT_ROLE = { owner: 1, manager: 2, member: 3, viewer: 4 };

export const PROJECT_ROLE_LABELS = {
  [PROJECT_ROLE.owner]: 'Chủ sở hữu',
  [PROJECT_ROLE.manager]: 'Quản lý dự án',
  [PROJECT_ROLE.member]: 'Thành viên thực hiện',
  [PROJECT_ROLE.viewer]: 'Người xem',
};

export function getProjectPermissions(project, user) {
  const isAdmin = user?.systemRole === 'Admin';
  const role = project?.members?.find((m) => m.userId === user?.userId)?.role;
  return {
    canManage: isAdmin || role === PROJECT_ROLE.owner || role === PROJECT_ROLE.manager,
    canEdit: isAdmin || (role !== undefined && role !== PROJECT_ROLE.viewer),
  };
}

export function getAssignableMembers(project, currentAssigneeId) {
  return (project?.members || []).filter(
    (m) => m.role !== PROJECT_ROLE.viewer || m.userId === currentAssigneeId,
  );
}
