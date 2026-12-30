import React, { useState, useEffect } from 'react';
import api from '../../services/api';
import { matchesSearch } from '../../utils/textSearch';
import Modal from '../../components/common/Modal';
import { useFeedback } from '../../context/FeedbackContext';
import { toDateInput } from '../../utils/dates';
import Navbar from '../../components/layout/Navbar';
import AssignmentOutlinedIcon from '@mui/icons-material/AssignmentOutlined';
import AccessTimeIcon from '@mui/icons-material/AccessTime';
import WarningAmberOutlinedIcon from '@mui/icons-material/WarningAmberOutlined';
import SearchIcon from '@mui/icons-material/Search';
import FilterListIcon from '@mui/icons-material/FilterList';
import ChatBubbleOutlineOutlinedIcon from '@mui/icons-material/ChatBubbleOutlineOutlined';
import CloseIcon from '@mui/icons-material/Close';

const STATUS_OPTIONS = [
  { id: 1, title: 'Cần làm', color: '#64748b' },
  { id: 2, title: 'Đang làm', color: '#2563eb' },
  { id: 3, title: 'Chờ duyệt', color: '#d97706' },
  { id: 4, title: 'Hoàn thành', color: '#10b981' },
];

export default function MyTasks() {
  const [tasks, setTasks] = useState([]);
  const [loading, setLoading] = useState(true);
  const [filterTab, setFilterTab] = useState('all');
  const [searchQuery, setSearchQuery] = useState('');
  const [selectedProject, setSelectedProject] = useState('all');
  const [selectedTask, setSelectedTask] = useState(null);
  const [commentText, setCommentText] = useState('');
  const [todayStr] = useState(() => toDateInput());
  const [loadError, setLoadError] = useState('');
  const { notifyError } = useFeedback();

  useEffect(() => {
    let isMounted = true;
    api.get('/tasks/my-tasks')
      .then((res) => {
        if (isMounted) setTasks(res.data);
      })
      .catch((err) => {
        if (isMounted) setLoadError(err.response?.data?.message || 'Không kết nối được máy chủ.');
      })
      .finally(() => {
        if (isMounted) setLoading(false);
      });
    return () => {
      isMounted = false;
    };
  }, []);

  const handleUpdateStatus = async (taskId, newStatus) => {
    try {
      const { data } = await api.patch(`/tasks/${taskId}/status`, { status: newStatus });
      const isOverdue = Boolean(data.dueDate) && data.dueDate.substring(0, 10) < todayStr && data.status !== 4;
      setTasks((prev) => prev.map((t) => (t.id === taskId ? { ...t, status: data.status, isOverdue } : t)));
    } catch (err) {
      notifyError(err, 'Không thể cập nhật trạng thái công việc.');
    }
  };

  const handleOpenTaskDetail = async (taskId) => {
    try {
      const res = await api.get(`/tasks/${taskId}`);
      setSelectedTask(res.data);
    } catch (err) {
      notifyError(err, 'Không mở được công việc.');
    }
  };

  const handleAddComment = async (e) => {
    e.preventDefault();
    if (!commentText.trim() || !selectedTask) return;
    try {
      const res = await api.post(`/tasks/${selectedTask.id}/comments`, { content: commentText });
      setSelectedTask(prev => ({
        ...prev,
        comments: [...prev.comments, res.data]
      }));
      setCommentText('');
      setTasks(prev => prev.map(t => t.id === selectedTask.id ? { ...t, commentCount: t.commentCount + 1 } : t));
    } catch (err) {
      notifyError(err, 'Không thể gửi bình luận.');
    }
  };

  const totalCount = tasks.length;
  const overdueCount = tasks.filter(t => t.isOverdue).length;
  const todayCount = tasks.filter(t => t.dueDate && t.dueDate.substring(0, 10) === todayStr && t.status !== 4).length;
  const inProgressCount = tasks.filter(t => t.status === 2).length;
  const completedCount = tasks.filter(t => t.status === 4).length;

  const uniqueProjects = Array.from(
    new Map(tasks.map(t => [t.projectId, { id: t.projectId, name: t.projectName, code: t.projectCode }])).values()
  );

  const filteredTasks = tasks.filter(task => {
    if (filterTab === 'today') {
      if (!task.dueDate || task.dueDate.substring(0, 10) !== todayStr || task.status === 4) return false;
    } else if (filterTab === 'overdue') {
      if (!task.isOverdue) return false;
    } else if (filterTab === 'in_progress') {
      if (task.status !== 2) return false;
    } else if (filterTab === 'completed') {
      if (task.status !== 4) return false;
    }

    if (selectedProject !== 'all' && task.projectId !== selectedProject) {
      return false;
    }

    if (searchQuery.trim()) {
      const matchTitle = matchesSearch(task.title, searchQuery);
      const matchCode = matchesSearch(task.taskCode, searchQuery);
      const matchProject = matchesSearch(task.projectName, searchQuery);
      if (!matchTitle && !matchCode && !matchProject) return false;
    }

    return true;
  });

  return (
    <div className="my-tasks-layout">
      <Navbar />

      <main className="main-content">
        <div className="content-header">
          <div>
            <h1>Không gian cá nhân</h1>
            <p>Theo dõi và xử lý các công việc được giao trên toàn bộ hệ thống dự án doanh nghiệp</p>
          </div>
        </div>

        <div className="my-tasks-kpi-grid">
          <div className="kpi-card kpi-total">
            <div className="kpi-info">
              <span className="kpi-label">Tổng việc được giao</span>
              <strong className="kpi-value">{totalCount}</strong>
            </div>
          </div>

          <div className="kpi-card kpi-overdue">
            <div className="kpi-info">
              <span className="kpi-label">Quá hạn</span>
              <strong className={`kpi-value ${overdueCount > 0 ? 'text-danger' : ''}`}>{overdueCount}</strong>
            </div>
          </div>

          <div className="kpi-card kpi-today">
            <div className="kpi-info">
              <span className="kpi-label">Đến hạn hôm nay</span>
              <strong className={`kpi-value ${todayCount > 0 ? 'text-warning' : ''}`}>{todayCount}</strong>
            </div>
          </div>

          <div className="kpi-card kpi-completed">
            <div className="kpi-info">
              <span className="kpi-label">Đã hoàn thành</span>
              <strong className="kpi-value">{completedCount}</strong>
            </div>
          </div>
        </div>

        <div className="my-tasks-toolbar">
          <div className="filter-tabs">
            <button 
              className={`filter-tab ${filterTab === 'all' ? 'active' : ''}`}
              onClick={() => setFilterTab('all')}
            >
              Tất cả ({totalCount})
            </button>
            <button 
              className={`filter-tab ${filterTab === 'today' ? 'active' : ''}`}
              onClick={() => setFilterTab('today')}
            >
              Hôm nay ({todayCount})
            </button>
            <button 
              className={`filter-tab ${filterTab === 'overdue' ? 'active' : ''}`}
              onClick={() => setFilterTab('overdue')}
            >
              Quá hạn ({overdueCount})
            </button>
            <button 
              className={`filter-tab ${filterTab === 'in_progress' ? 'active' : ''}`}
              onClick={() => setFilterTab('in_progress')}
            >
              Đang làm ({inProgressCount})
            </button>
            <button 
              className={`filter-tab ${filterTab === 'completed' ? 'active' : ''}`}
              onClick={() => setFilterTab('completed')}
            >
              Đã xong ({completedCount})
            </button>
          </div>

          <div className="search-filter-group">
            <div className="search-box">
              <SearchIcon fontSize="small" className="search-icon" />
              <input 
                type="text" 
                placeholder="Tìm mã hoặc tên công việc..."
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
              />
            </div>

            <div className="project-select-box">
              <FilterListIcon fontSize="small" className="select-icon" />
              <select 
                value={selectedProject} 
                onChange={(e) => setSelectedProject(e.target.value)}
              >
                <option value="all">Tất cả dự án</option>
                {uniqueProjects.map(p => (
                  <option key={p.id} value={p.id}>[{p.code}] {p.name}</option>
                ))}
              </select>
            </div>
          </div>
        </div>

        {loading ? (
          <div className="loading-state">Đang tải danh sách công việc cá nhân...</div>
        ) : loadError ? (
          <div className="empty-state">
            <WarningAmberOutlinedIcon style={{ fontSize: 52, color: '#b91c1c' }} />
            <h3>Chưa tải được công việc</h3>
            <p>{loadError}</p>
            <button type="button" className="btn-primary" onClick={() => window.location.reload()}>Thử lại</button>
          </div>
        ) : filteredTasks.length === 0 ? (
          <div className="empty-state">
            <AssignmentOutlinedIcon style={{ fontSize: 60, color: '#94a3b8' }} />
            <h3>Không có công việc nào trong danh mục này</h3>
            <p>Các công việc được phân công cho bạn hoặc do bạn tạo sẽ xuất hiện tại đây.</p>
          </div>
        ) : (
          <div className="my-tasks-list">
            {filteredTasks.map(task => {
              const priorityText = task.priority === 4 ? 'Khẩn cấp' : task.priority === 3 ? 'Cao' : task.priority === 2 ? 'Trung bình' : 'Thấp';
              return (
                <div 
                  key={task.id} 
                  className={`my-task-row ${task.status === 4 ? 'row-done' : ''}`}
                >
                  <div className="task-row-main" onClick={() => handleOpenTaskDetail(task.id)}>
                    <div className="task-meta-top">
                      <span className="badge-code">{task.projectCode}</span>
                      <span className="project-name-tag">{task.projectName}</span>
                      <span className="task-code-tag">{task.taskCode}</span>
                      <span className={`priority-badge priority-${task.priority}`}>
                        {priorityText}
                      </span>
                      {task.isOverdue && (
                        <span className="badge-overdue">
                          <WarningAmberOutlinedIcon style={{ fontSize: 13 }} /> Quá hạn
                        </span>
                      )}
                    </div>

                    <h3 className="task-row-title">{task.title}</h3>

                    {task.description && (
                      <p className="task-row-desc">{task.description}</p>
                    )}

                    <div className="task-meta-bottom">
                      {task.dueDate && (
                        <span className={`due-date-tag ${task.isOverdue ? 'text-danger font-bold' : ''}`}>
                          <AccessTimeIcon style={{ fontSize: 14 }} />
                          Hạn chót: {new Date(task.dueDate).toLocaleDateString('vi-VN')}
                        </span>
                      )}
                      <span className="comments-tag">
                        <ChatBubbleOutlineOutlinedIcon style={{ fontSize: 14 }} />
                        {task.commentCount} thảo luận
                      </span>
                    </div>
                  </div>

                  <div className="task-row-actions">
                    <label>Trạng thái</label>
                    <select
                      value={task.status}
                      disabled={!task.canEdit}
                      title={task.canEdit ? undefined : 'Bạn chỉ có quyền xem trong dự án này'}
                      onChange={(e) => handleUpdateStatus(task.id, parseInt(e.target.value))}
                      className={`status-select status-${task.status}`}
                    >
                      {STATUS_OPTIONS.map(opt => (
                        <option key={opt.id} value={opt.id}>
                          {opt.title}
                        </option>
                      ))}
                    </select>
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </main>

      {selectedTask && (
        <Modal label={`Công việc ${selectedTask.taskCode}`} className="task-detail-modal" onClose={() => setSelectedTask(null)}>
          <div className="detail-modal-header">
            <div>
              <span className="task-code">{selectedTask.taskCode}</span>
              <h2>{selectedTask.title}</h2>
            </div>
            <button onClick={() => setSelectedTask(null)} className="btn-close" aria-label="Đóng">
              <CloseIcon fontSize="small" />
            </button>
          </div>

          <p className="detail-desc">{selectedTask.description || 'Chưa có mô tả chi tiết.'}</p>

          <div className="comments-section">
            <h3><ChatBubbleOutlineOutlinedIcon fontSize="small" /> Thảo luận & ghi chú ({selectedTask.comments?.length || 0})</h3>
            
            <div className="comments-list">
              {selectedTask.comments?.map(c => (
                <div key={c.id} className="comment-item">
                  <div className="comment-user">
                    <strong>{c.userFullName}</strong>
                    <span>{new Date(c.createdAt).toLocaleTimeString('vi-VN')} {new Date(c.createdAt).toLocaleDateString('vi-VN')}</span>
                  </div>
                  <p className="comment-body">{c.content}</p>
                </div>
              ))}
            </div>

            <form onSubmit={handleAddComment} className="comment-form">
              <input 
                type="text" 
                placeholder="Viết bình luận, phản hồi công việc..."
                value={commentText}
                onChange={(e) => setCommentText(e.target.value)}
              />
              <button type="submit" className="btn-primary">Gửi</button>
            </form>
          </div>
        </Modal>
      )}
    </div>
  );
}
