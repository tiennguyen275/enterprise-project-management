import React, { useState } from 'react';
import api from '../../services/api';
import Modal from '../common/Modal';
import UserAvatar from '../common/UserAvatar';
import { useFeedback } from '../../context/FeedbackContext';
import { PROJECT_ROLE, PROJECT_ROLE_LABELS } from '../../utils/projectRoles';
import DeleteOutlineOutlinedIcon from '@mui/icons-material/DeleteOutlineOutlined';
import ErrorOutlineOutlinedIcon from '@mui/icons-material/ErrorOutlineOutlined';

const ASSIGNABLE_ROLES = [PROJECT_ROLE.manager, PROJECT_ROLE.member, PROJECT_ROLE.viewer];

function RoleOptions() {
  return ASSIGNABLE_ROLES.map((role) => (
    <option key={role} value={role}>{PROJECT_ROLE_LABELS[role]}</option>
  ));
}

export default function ProjectMembersModal({ project, canManage, onClose, onChanged }) {
  const { notify, confirm } = useFeedback();
  const [email, setEmail] = useState('');
  const [role, setRole] = useState(PROJECT_ROLE.member);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');

  const run = async (action, successText, fallback) => {
    setSaving(true);
    setError('');
    try {
      await action();
      await onChanged();
      notify('success', successText);
      return true;
    } catch (err) {
      setError(err.response?.data?.message || fallback);
      return false;
    } finally {
      setSaving(false);
    }
  };

  const handleInvite = async (e) => {
    e.preventDefault();
    const added = await run(
      () => api.post(`/projects/${project.id}/members?email=${encodeURIComponent(email)}&role=${role}`),
      'Đã thêm thành viên vào dự án',
      'Không thể thêm thành viên.',
    );
    if (added) setEmail('');
  };

  const handleRemove = async (member) => {
    const accepted = await confirm({
      title: 'Gỡ thành viên?',
      message: `${member.fullName} sẽ không còn xem được dự án này. Công việc đang giao vẫn được giữ lại.`,
      confirmLabel: 'Gỡ thành viên',
    });
    if (!accepted) return;
    run(
      () => api.delete(`/projects/${project.id}/members/${member.userId}`),
      `Đã gỡ ${member.fullName} khỏi dự án`,
      'Không thể gỡ thành viên.',
    );
  };

  return (
    <Modal label="Thành viên dự án" onClose={onClose}>
      <h2>Thành viên dự án ({project.members.length})</h2>
      <p>
        {canManage
          ? 'Người xem chỉ đọc và bình luận, không sửa được dữ liệu của dự án'
          : 'Chỉ quản lý dự án mới thêm, gỡ hoặc đổi vai trò thành viên'}
      </p>

      {error && (
        <div className="alert-error" role="alert">
          <ErrorOutlineOutlinedIcon fontSize="small" />
          <span>{error}</span>
        </div>
      )}

      <ul className="project-member-list">
        {project.members.map((m) => (
          <li key={m.userId}>
            <UserAvatar name={m.fullName} email={m.email} avatarUrl={m.avatarUrl} size="sm" />
            <div className="member-identity">
              <strong>{m.fullName}</strong>
              <span>{m.email}</span>
            </div>
            {canManage && m.role !== PROJECT_ROLE.owner ? (
              <>
                <select
                  aria-label={`Vai trò của ${m.fullName}`}
                  value={m.role}
                  disabled={saving}
                  onChange={(e) => run(
                    () => api.patch(`/projects/${project.id}/members/${m.userId}/role`, { role: parseInt(e.target.value, 10) }),
                    `Đã đổi vai trò của ${m.fullName}`,
                    'Không thể đổi vai trò.',
                  )}
                >
                  <RoleOptions />
                </select>
                <button
                  type="button"
                  className="btn-remove-member"
                  aria-label={`Gỡ ${m.fullName} khỏi dự án`}
                  title="Gỡ khỏi dự án"
                  disabled={saving}
                  onClick={() => handleRemove(m)}
                >
                  <DeleteOutlineOutlinedIcon style={{ fontSize: 18 }} />
                </button>
              </>
            ) : (
              <span className="member-role">{PROJECT_ROLE_LABELS[m.role]}</span>
            )}
          </li>
        ))}
      </ul>

      {canManage ? (
        <form onSubmit={handleInvite}>
          <div className="form-row">
            <div className="form-group">
              <label htmlFor="member-email">Email người được mời *</label>
              <input
                id="member-email"
                type="email"
                required
                data-autofocus
                placeholder="thanhvien@congty.com"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
              />
            </div>
            <div className="form-group">
              <label htmlFor="member-role">Vai trò</label>
              <select id="member-role" value={role} onChange={(e) => setRole(parseInt(e.target.value, 10))}>
                <RoleOptions />
              </select>
            </div>
          </div>
          <div className="modal-actions">
            <button type="button" onClick={onClose} className="btn-secondary">Đóng</button>
            <button type="submit" className="btn-primary" disabled={saving}>Thêm thành viên</button>
          </div>
        </form>
      ) : (
        <div className="modal-actions">
          <button type="button" onClick={onClose} className="btn-secondary">Đóng</button>
        </div>
      )}
    </Modal>
  );
}
