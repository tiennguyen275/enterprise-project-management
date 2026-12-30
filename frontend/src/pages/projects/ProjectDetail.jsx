import React, { useState, useEffect, useRef, useCallback } from 'react';
import { useAuth } from '../../context/AuthContext';
import { useFeedback } from '../../context/FeedbackContext';
import { PROJECT_ROLE, getAssignableMembers, getProjectPermissions } from '../../utils/projectRoles';
import { toDateInput } from '../../utils/dates';
import { createProjectHubConnection } from '../../services/signalr';
import ForumOutlinedIcon from '@mui/icons-material/ForumOutlined';
import AccountTreeOutlinedIcon from '@mui/icons-material/AccountTreeOutlined';
import { useParams, Link, useSearchParams, useNavigate } from 'react-router-dom';
import api from '../../services/api';
import Navbar from '../../components/layout/Navbar';
import Modal from '../../components/common/Modal';
import AssigneeSelect from '../../components/common/AssigneeSelect';
import KanbanTab from '../../components/projects/KanbanTab';
import CpmGanttTab from '../../components/projects/CpmGanttTab';
import ProjectChatTab from '../../components/projects/ProjectChatTab';
import HealthReportsTab from '../../components/projects/HealthReportsTab';
import MeetingNotesTab from '../../components/projects/MeetingNotesTab';
import AnalyticsAuditTab from '../../components/projects/AnalyticsAuditTab';
import TaskDetailModal from '../../components/projects/TaskDetailModal';
import { deleteIfExists } from '../../utils/apiDelete';
import { mergeTaskForm, toTaskForm } from '../../utils/taskForm';
import ProjectMembersModal from '../../components/projects/ProjectMembersModal';
import ProjectSettingsModal from '../../components/projects/ProjectSettingsModal';
import ArrowBackIcon from '@mui/icons-material/ArrowBack';
import AddIcon from '@mui/icons-material/Add';
import SettingsOutlinedIcon from '@mui/icons-material/SettingsOutlined';
import ErrorOutlineOutlinedIcon from '@mui/icons-material/ErrorOutlineOutlined';
import PeopleAltOutlinedIcon from '@mui/icons-material/PeopleAltOutlined';
import BarChartOutlinedIcon from '@mui/icons-material/BarChartOutlined';
import ViewKanbanOutlinedIcon from '@mui/icons-material/ViewKanbanOutlined';
import DescriptionOutlinedIcon from '@mui/icons-material/DescriptionOutlined';
import AssessmentOutlinedIcon from '@mui/icons-material/AssessmentOutlined';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutlineOutlined';
import WarningAmberOutlinedIcon from '@mui/icons-material/WarningAmberOutlined';

const COLUMNS = [
  { id: 1, title: 'Cần làm', color: '#64748b' },
  { id: 2, title: 'Đang làm', color: '#2563eb' },
  { id: 3, title: 'Chờ duyệt', color: '#eab308' },
  { id: 4, title: 'Hoàn thành', color: '#10b981' },
];

const HEALTH_LABELS = {
  1: 'Đúng tiến độ',
  2: 'Có rủi ro',
  3: 'Chậm tiến độ',
};

export default function ProjectDetail() {
  const { id } = useParams();
  return <ProjectWorkspace key={id} id={id} />;
}

function ProjectWorkspace({ id }) {
  const { notify, notifyError, confirm } = useFeedback();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const requestedTaskId = searchParams.get('taskId');
  const [showSettingsModal, setShowSettingsModal] = useState(false);

  const [activeTab, setActiveTab] = useState('kanban');
  const [project, setProject] = useState(null);
  const [tasks, setTasks] = useState([]);
  const [analytics, setAnalytics] = useState(null);
  const [notes, setNotes] = useState([]);
  const [healthOverview, setHealthOverview] = useState(null);
  const [activities, setActivities] = useState([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const loadSequenceRef = useRef(0);
  const refreshTimerRef = useRef(null);

  const [draggedTaskId, setDraggedTaskId] = useState(null);
  const [dragOverColId, setDragOverColId] = useState(null);

  const [showTaskModal, setShowTaskModal] = useState(false);
  const [creatingTask, setCreatingTask] = useState(false);
  const [newTask, setNewTask] = useState({
    title: '',
    description: '',
    priority: 2,
    dueDate: '',
    estimatedHours: '',
    assigneeId: ''
  });

  const [showMemberModal, setShowMemberModal] = useState(false);

  const [showNoteModal, setShowNoteModal] = useState(false);
  const [newNote, setNewNote] = useState(() => ({
    title: '',
    meetingDate: toDateInput(),
    attendees: '',
    content: '',
    actionItems: ''
  }));

  const [timeframeFilter, setTimeframeFilter] = useState({ startDate: '', endDate: '' });
  const timeframeRef = useRef(timeframeFilter);
  const [showReportModal, setShowReportModal] = useState(false);
  const [reportError, setReportError] = useState('');
  const [needsOutOfRangeConfirm, setNeedsOutOfRangeConfirm] = useState(false);
  const [newReport, setNewReport] = useState(() => {
    const today = new Date();
    const weekAgo = new Date(today.getTime() - 7 * 24 * 60 * 60 * 1000);
    return {
      title: '',
      reportStartDate: toDateInput(weekAgo),
      reportEndDate: toDateInput(today),
      healthRating: 1,
      keyAccomplishments: '',
      upcomingPlan: '',
      risksAndBlockers: ''
    };
  });

  const [kanbanSearch, setKanbanSearch] = useState('');
  const [kanbanAssignee, setKanbanAssignee] = useState('ALL');
  const [kanbanPriority, setKanbanPriority] = useState('ALL');

  const [selectedTask, setSelectedTask] = useState(null);
  const selectedTaskRef = useRef(null);
  const formBaseRef = useRef(null);
  const latestTasksRef = useRef(new Map());
  const patchQueueRef = useRef(Promise.resolve());
  const [taskEditForm, setTaskEditForm] = useState({
    title: '',
    description: '',
    status: 1,
    priority: 2,
    dueDate: '',
    estimatedHours: '',
    actualHours: '',
    assigneeId: ''
  });
  const [newSubtaskTitle, setNewSubtaskTitle] = useState('');
  const [commentText, setCommentText] = useState('');
  const [aiInsight, setAiInsight] = useState(null);
  const [aiInsightLoading, setAiInsightLoading] = useState(false);
  const [aiInsightError, setAiInsightError] = useState('');
  const [subtaskSuggestions, setSubtaskSuggestions] = useState([]);
  const [suggestionLoading, setSuggestionLoading] = useState(false);
  const [suggestionError, setSuggestionError] = useState('');
  const [assigneeSuggestions, setAssigneeSuggestions] = useState([]);
  const { user: currentUser } = useAuth();
  const [chatMessages, setChatMessages] = useState([]);
  const [chatLoading, setChatLoading] = useState(true);
  const [chatInput, setChatInput] = useState('');
  const [chatSending, setChatSending] = useState(false);
  const [aiThinking, setAiThinking] = useState(false);
  const [signalRConnected, setSignalRConnected] = useState(null);
  const chatBottomRef = useRef(null);
  const aiThinkingTimerRef = useRef(null);
  const [scheduleData, setScheduleData] = useState(null);
  const [scheduleLoading, setScheduleLoading] = useState(false);
  const [showDependencyModal, setShowDependencyModal] = useState(false);
  const [newDep, setNewDep] = useState({ predecessorTaskId: '', successorTaskId: '', lagDays: 0 });
  const [depError, setDepError] = useState('');

  const loadProject = useCallback(async () => {
    const sequence = ++loadSequenceRef.current;
    const { startDate, endDate } = timeframeRef.current;
    const params = new URLSearchParams();
    if (startDate) params.append('startDate', startDate);
    if (endDate) params.append('endDate', endDate);
    const healthQuery = params.toString() ? `?${params.toString()}` : '';

    try {
      const [projRes, tasksRes, analyticsRes, notesRes, healthRes, scheduleRes, activitiesRes] = await Promise.all([
        api.get(`/projects/${id}`),
        api.get(`/tasks/project/${id}`),
        api.get(`/projects/${id}/analytics`),
        api.get(`/meetingnotes/project/${id}`),
        api.get(`/status-reports/project/${id}${healthQuery}`),
        api.get(`/projects/${id}/schedule`),
        api.get(`/projects/${id}/activities`)
      ]);
      if (sequence !== loadSequenceRef.current) return;
      setProject(projRes.data);
      setTasks(tasksRes.data);
      setAnalytics(analyticsRes.data);
      setNotes(notesRes.data);
      setHealthOverview(healthRes.data);
      setScheduleData(scheduleRes.data);
      setActivities(activitiesRes.data || []);
      setLoadError('');
    } catch (err) {
      if (sequence !== loadSequenceRef.current) return;
      setLoadError(err.response?.data?.message || 'Không kết nối được máy chủ.');
    } finally {
      if (sequence === loadSequenceRef.current) setLoading(false);
    }
  }, [id]);

  const refreshSoon = useCallback(() => {
    clearTimeout(refreshTimerRef.current);
    refreshTimerRef.current = setTimeout(loadProject, 400);
  }, [loadProject]);

  useEffect(() => {
    refreshTimerRef.current = setTimeout(loadProject, 0);
    return () => {
      loadSequenceRef.current += 1;
      clearTimeout(refreshTimerRef.current);
    };
  }, [loadProject]);

  const handleSendMessage = async (e, forceAskAi = false, directText = null) => {
    if (e && e.preventDefault) e.preventDefault();
    const textToSend = directText || chatInput;
    if (!textToSend || !textToSend.trim() || chatSending) return;

    const lower = textToSend.toLowerCase();
    const isAskingAi = forceAskAi || lower.includes('@ai') || lower.startsWith('/ai');

    if (!directText) {
      setChatInput('');
    }
    setChatSending(true);
    if (isAskingAi) {
      setAiThinking(true);
      if (aiThinkingTimerRef.current) clearTimeout(aiThinkingTimerRef.current);
      aiThinkingTimerRef.current = setTimeout(() => {
        setAiThinking(false);
      }, 25000);
    }
    try {
      const res = await api.post(`/projects/${id}/messages`, {
        content: textToSend.trim(),
        askAi: isAskingAi,
      });
      if (res.data) {
        setChatMessages((prev) => {
          if (prev.some((m) => m.id === res.data.id)) return prev;
          return [...prev, res.data];
        });
      }
    } catch (err) {
      if (!directText) setChatInput(textToSend);
      notifyError(err, 'Không thể gửi tin nhắn.');
      setAiThinking(false);
    } finally {
      setChatSending(false);
    }
  };

  useEffect(() => {
    if (!id) return;

    api.get(`/projects/${id}/messages`)
      .then((res) => {
        setChatMessages(res.data || []);
      })
      .catch((err) => {
        console.error('Lỗi tải tin nhắn dự án:', err);
      })
      .finally(() => {
        setChatLoading(false);
      });

    let connectionLost = false;
    const hub = createProjectHubConnection(id, {
      onProjectMessage: (message) => {
        setChatMessages((prev) => {
          if (prev.some((m) => m.id === message.id)) return prev;
          return [...prev, message];
        });
        if (message.isAiGenerated) {
          setAiThinking(false);
          if (aiThinkingTimerRef.current) clearTimeout(aiThinkingTimerRef.current);
        } else if (
          message.content &&
          (message.content.toLowerCase().includes('@ai') || message.content.toLowerCase().startsWith('/ai'))
        ) {
          setAiThinking(true);
          if (aiThinkingTimerRef.current) clearTimeout(aiThinkingTimerRef.current);
          aiThinkingTimerRef.current = setTimeout(() => {
            setAiThinking(false);
          }, 25000);
        }
      },
      onTaskUpdate: ({ task, action }) => {
        if (!task || task.parentTaskId) return;
        if (action === 'deleted') {
          latestTasksRef.current.delete(task.id);
          setTasks((prev) => prev.filter((t) => t.id !== task.id));
          setSelectedTask((prev) => (prev && prev.id === task.id ? null : prev));
          refreshSoon();
          return;
        }
        if (action === 'created') {
          setTasks((prev) => {
            if (prev.some((t) => t.id === task.id)) return prev;
            return [task, ...prev];
          });
        } else {
          setTasks((prev) => {
            const exists = prev.some((t) => t.id === task.id);
            if (!exists) return [task, ...prev];
            return prev.map((t) => (t.id === task.id ? { ...t, ...task } : t));
          });
        }
        if (latestTasksRef.current.has(task.id)) latestTasksRef.current.set(task.id, task);
        setSelectedTask((prev) => (prev && prev.id === task.id ? { ...prev, ...task } : prev));
        refreshSoon();
      },
      onProjectDataChanged: refreshSoon,
      onConnectionChange: (connected) => {
        if (connected && connectionLost) refreshSoon();
        connectionLost = !connected;
        setSignalRConnected(connected);
      },
    });

    return () => {
      hub.stop();
    };
  }, [id, refreshSoon]);

  useEffect(() => {
    if (activeTab === 'chat') {
      chatBottomRef.current?.scrollIntoView({ behavior: 'smooth' });
    }
  }, [chatMessages, aiThinking, activeTab]);

  useEffect(() => {
    return () => {
      if (aiThinkingTimerRef.current) clearTimeout(aiThinkingTimerRef.current);
    };
  }, []);

  const fetchScheduleData = async () => {
    try {
      setScheduleLoading(true);
      const res = await api.get(`/projects/${id}/schedule`);
      setScheduleData(res.data);
    } catch (err) {
      console.error('Lỗi tải dữ liệu đường găng CPM:', err);
    } finally {
      setScheduleLoading(false);
    }
  };

  const handleAddDependency = async (e) => {
    e.preventDefault();
    setDepError('');
    if (!newDep.predecessorTaskId || !newDep.successorTaskId) {
      setDepError('Vui lòng chọn cả công việc trước và công việc sau.');
      return;
    }
    if (newDep.predecessorTaskId === newDep.successorTaskId) {
      setDepError('Công việc không thể phụ thuộc vào chính nó.');
      return;
    }
    try {
      await api.post(`/projects/${id}/dependencies`, {
        predecessorTaskId: newDep.predecessorTaskId,
        successorTaskId: newDep.successorTaskId,
        lagDays: parseInt(newDep.lagDays || 0, 10),
      });
      setShowDependencyModal(false);
      setNewDep({ predecessorTaskId: '', successorTaskId: '', lagDays: 0 });
      fetchScheduleData();
    } catch (err) {
      setDepError(err.response?.data?.message || 'Lỗi thêm ràng buộc công việc.');
    }
  };

  const handleDeleteDependency = async (depId) => {
    try {
      await deleteIfExists(`/projects/${id}/dependencies/${depId}`);
      fetchScheduleData();
    } catch (err) {
      notifyError(err, 'Không thể xóa ràng buộc.');
    }
  };

  const fetchHealthOverview = async (start, end) => {
    try {
      const params = new URLSearchParams();
      if (start) params.append('startDate', start);
      if (end) params.append('endDate', end);
      const query = params.toString() ? `?${params.toString()}` : '';
      const res = await api.get(`/status-reports/project/${id}${query}`);
      setHealthOverview(res.data);
    } catch (err) {
      console.error('Lỗi tải báo cáo sức khỏe dự án:', err);
    }
  };

  const handleCreateTask = async (e) => {
    e.preventDefault();
    if (creatingTask) return;
    setCreatingTask(true);
    try {
      const { data: created } = await api.post('/tasks', {
        projectId: id,
        title: newTask.title,
        description: newTask.description,
        priority: parseInt(newTask.priority),
        dueDate: newTask.dueDate ? new Date(newTask.dueDate).toISOString() : null,
        estimatedHours: newTask.estimatedHours ? parseFloat(newTask.estimatedHours) : null,
        assigneeId: newTask.assigneeId || null
      });
      setShowTaskModal(false);
      setNewTask({ title: '', description: '', priority: 2, dueDate: '', estimatedHours: '', assigneeId: '' });
      setTasks((prev) => (prev.some((t) => t.id === created.id) ? prev : [created, ...prev]));
      notify('success', `Đã tạo công việc ${created.taskCode}`);
      refreshSoon();
    } catch (err) {
      notifyError(err, 'Không thể tạo công việc.');
    } finally {
      setCreatingTask(false);
    }
  };

  const handleUpdateStatus = async (taskId, newStatus) => {
    const task = tasks.find((t) => t.id === taskId);
    if (!task || task.status === newStatus) return;
    setTasks((prev) => prev.map((t) => (t.id === taskId ? { ...t, status: newStatus } : t)));
    try {
      const res = await api.patch(`/tasks/${taskId}/status`, { status: newStatus });
      setTasks((prev) => prev.map((t) => (t.id === taskId ? res.data : t)));
    } catch (err) {
      setTasks((prev) => prev.map((t) => (t.id === taskId ? { ...t, status: task.status } : t)));
      notifyError(err, 'Không thể cập nhật trạng thái.');
    } finally {
      refreshSoon();
    }
  };

  const handleDragStart = (e, taskId) => {
    setDraggedTaskId(taskId);
    e.dataTransfer.setData('text/plain', taskId);
    e.dataTransfer.effectAllowed = 'move';
  };

  const handleDragOver = (e, colId) => {
    e.preventDefault();
    e.dataTransfer.dropEffect = 'move';
    if (dragOverColId !== colId) {
      setDragOverColId(colId);
    }
  };

  const handleDragLeave = (e, colId) => {
    if (dragOverColId === colId) {
      setDragOverColId(null);
    }
  };

  const handleDrop = async (e, colId) => {
    e.preventDefault();
    setDragOverColId(null);
    const taskId = e.dataTransfer.getData('text/plain') || draggedTaskId;
    if (taskId) {
      handleUpdateStatus(taskId, colId);
    }
    setDraggedTaskId(null);
  };

  const handleCreateNote = async (e) => {
    e.preventDefault();
    try {
      await api.post('/meetingnotes', {
        projectId: id,
        title: newNote.title,
        meetingDate: new Date(newNote.meetingDate).toISOString(),
        attendees: newNote.attendees,
        content: newNote.content,
        actionItems: newNote.actionItems
      });
      setShowNoteModal(false);
      setNewNote({
        title: '',
        meetingDate: toDateInput(),
        attendees: '',
        content: '',
        actionItems: ''
      });
      const notesRes = await api.get(`/meetingnotes/project/${id}`);
      setNotes(notesRes.data);
    } catch (err) {
      notifyError(err, 'Không thể lưu biên bản.');
    }
  };

  const handleDeleteNote = async (noteId) => {
    const accepted = await confirm({
      title: 'Xóa biên bản?',
      message: 'Biên bản cuộc họp này sẽ không còn hiển thị với cả nhóm.',
      confirmLabel: 'Xóa biên bản',
    });
    if (!accepted) return;
    try {
      await deleteIfExists(`/meetingnotes/${noteId}`);
      setNotes(prev => prev.filter(n => n.id !== noteId));
    } catch (err) {
      notifyError(err, 'Không thể xóa biên bản.');
    }
  };

  const handleTimeframeChange = (field, value) => {
    const updated = { ...timeframeFilter, [field]: value };
    timeframeRef.current = updated;
    setTimeframeFilter(updated);
    fetchHealthOverview(updated.startDate, updated.endDate);
  };

  const handleOpenReportModal = () => {
    setReportError('');
    setNeedsOutOfRangeConfirm(false);
    setNewReport(prev => ({
      ...prev,
      healthRating: healthOverview?.suggestedRating || 1
    }));
    setShowReportModal(true);
  };

  const submitStatusReport = async (skipWarning) => {
    setReportError('');
    try {
      await api.post('/status-reports', {
        projectId: id,
        title: newReport.title,
        reportStartDate: new Date(newReport.reportStartDate).toISOString(),
        reportEndDate: new Date(newReport.reportEndDate).toISOString(),
        healthRating: parseInt(newReport.healthRating),
        keyAccomplishments: newReport.keyAccomplishments,
        upcomingPlan: newReport.upcomingPlan,
        risksAndBlockers: newReport.risksAndBlockers,
        skipOutOfRangeWarning: skipWarning
      });
      setShowReportModal(false);
      setNeedsOutOfRangeConfirm(false);
      setNewReport(prev => ({
        ...prev,
        title: '',
        keyAccomplishments: '',
        upcomingPlan: '',
        risksAndBlockers: ''
      }));
      fetchHealthOverview(timeframeFilter.startDate, timeframeFilter.endDate);
    } catch (err) {
      const msg = err.response?.data?.message || 'Không thể lưu báo cáo trạng thái.';
      if (msg.includes('HAVE_TASK_OUT_OF_RANGE')) {
        setNeedsOutOfRangeConfirm(true);
        setReportError('Phát hiện có công việc được tạo ngoài khoảng thời gian kỳ báo cáo đã chọn. Bạn có muốn tiếp tục lưu báo cáo không?');
      } else {
        setReportError(msg);
      }
    }
  };

  const handleCreateReport = (e) => {
    e.preventDefault();
    submitStatusReport(needsOutOfRangeConfirm);
  };

  const handleDeleteReport = async (reportId) => {
    const accepted = await confirm({
      title: 'Xóa báo cáo?',
      message: 'Báo cáo trạng thái này sẽ không còn hiển thị với cả nhóm.',
      confirmLabel: 'Xóa báo cáo',
    });
    if (!accepted) return;
    try {
      await deleteIfExists(`/status-reports/${reportId}`);
      fetchHealthOverview(timeframeFilter.startDate, timeframeFilter.endDate);
    } catch (err) {
      notifyError(err, 'Không thể xóa báo cáo trạng thái.');
    }
  };

  const syncTaskEditForm = (taskData) => setTaskEditForm(toTaskForm(taskData));

  useEffect(() => {
    if (!requestedTaskId) return undefined;
    let isMounted = true;
    api.get(`/tasks/${requestedTaskId}`)
      .then((res) => {
        if (!isMounted || !res.data) return;
        setNewSubtaskTitle('');
        setSubtaskSuggestions([]);
        setSuggestionError('');
        setAssigneeSuggestions([]);
        setSelectedTask(res.data);
        syncTaskEditForm(res.data);
        setSearchParams({}, { replace: true });
      })
      .catch((err) => {
        notifyError(err, 'Không mở được công việc.');
      });
    return () => {
      isMounted = false;
    };
  }, [requestedTaskId, setSearchParams, notifyError]);

  const handleOpenTaskDetail = async (taskId) => {
    try {
      setNewSubtaskTitle('');
      setSubtaskSuggestions([]);
      setSuggestionError('');
      setAssigneeSuggestions([]);
      const res = await api.get(`/tasks/${taskId}`);
      setSelectedTask(res.data);
      syncTaskEditForm(res.data);
    } catch (err) {
      notifyError(err, 'Không mở được công việc.');
    }
  };

  useEffect(() => {
    const previous = formBaseRef.current;
    selectedTaskRef.current = selectedTask;
    formBaseRef.current = selectedTask;
    if (!selectedTask) return;
    latestTasksRef.current.set(selectedTask.id, selectedTask);
    if (previous?.id === selectedTask.id) {
      setTaskEditForm((form) => mergeTaskForm(form, previous, selectedTask));
    }
  }, [selectedTask]);

  const handlePatchTask = (patch) => {
    const targetTaskId = selectedTaskRef.current?.id;
    if (!targetTaskId) return Promise.resolve(null);

    const runPatch = async () => {
      const base = latestTasksRef.current.get(targetTaskId);
      if (!base) return null;
      const payload = {
        title: patch.title !== undefined ? patch.title : base.title,
        description: patch.description !== undefined ? patch.description : (base.description || ''),
        status: patch.status !== undefined ? parseInt(patch.status, 10) : base.status,
        priority: patch.priority !== undefined ? parseInt(patch.priority, 10) : base.priority,
        dueDate: patch.dueDate !== undefined
          ? (patch.dueDate ? new Date(patch.dueDate).toISOString() : null)
          : (base.dueDate || null),
        estimatedHours: patch.estimatedHours !== undefined
          ? (patch.estimatedHours !== '' && patch.estimatedHours !== null ? parseFloat(patch.estimatedHours) : null)
          : (base.estimatedHours ?? null),
        actualHours: patch.actualHours !== undefined
          ? (patch.actualHours !== '' && patch.actualHours !== null ? parseFloat(patch.actualHours) : null)
          : (base.actualHours ?? null),
        assigneeId: patch.assigneeId !== undefined
          ? (patch.assigneeId || null)
          : (base.assigneeId || null),
      };
      const res = await api.put(`/tasks/${targetTaskId}`, payload);
      latestTasksRef.current.set(targetTaskId, res.data);
      setTasks((prev) => prev.map((t) => (t.id === targetTaskId ? { ...t, ...res.data } : t)));
      if (selectedTaskRef.current?.id === targetTaskId) {
        selectedTaskRef.current = res.data;
        setSelectedTask(res.data);
      }
      refreshSoon();
      return res.data;
    };

    const queued = patchQueueRef.current.then(runPatch, runPatch);
    patchQueueRef.current = queued.catch(() => {});
    return queued;
  };

  const handleDeleteTask = async () => {
    if (!selectedTask) return;
    const accepted = await confirm({
      title: `Xóa công việc ${selectedTask.taskCode}?`,
      message: `"${selectedTask.title}" và các việc con sẽ bị xóa khỏi dự án.`,
      confirmLabel: 'Xóa công việc',
    });
    if (!accepted) return;
    try {
      await deleteIfExists(`/tasks/${selectedTask.id}`);
      latestTasksRef.current.delete(selectedTask.id);
      setSelectedTask(null);
      setTasks((prev) => prev.filter((t) => t.id !== selectedTask.id));
      notify('success', `Đã xóa công việc ${selectedTask.taskCode}`);
      refreshSoon();
    } catch (err) {
      notifyError(err, 'Không thể xóa công việc.');
    }
  };

  const createSubtask = async (title) => {
    const parentAssigneeIsMember = project?.members?.some((m) => m.userId === selectedTask.assigneeId && m.role !== PROJECT_ROLE.viewer);
    await api.post('/tasks', {
      projectId: id,
      title,
      description: null,
      priority: 2,
      dueDate: null,
      estimatedHours: null,
      assigneeId: parentAssigneeIsMember ? selectedTask.assigneeId : null,
      parentTaskId: selectedTask.id
    });
    const refreshed = await api.get(`/tasks/${selectedTask.id}`);
    setSelectedTask(refreshed.data);
    setTasks(prev => prev.map(t => t.id === selectedTask.id ? refreshed.data : t));
  };

  const handleAddSubtask = async (e) => {
    e.preventDefault();
    if (!newSubtaskTitle.trim() || !selectedTask) return;
    try {
      await createSubtask(newSubtaskTitle.trim());
      setNewSubtaskTitle('');
    } catch (err) {
      notifyError(err, 'Không thể thêm công việc con.');
    }
  };

  const handleRequestInsight = async () => {
    setAiInsightLoading(true);
    setAiInsightError('');
    try {
      const res = await api.post(`/ai/projects/${id}/insight`);
      setAiInsight(res.data);
    } catch (err) {
      setAiInsightError(err.response?.data?.message || 'Không thể lấy nhận xét từ AI.');
    } finally {
      setAiInsightLoading(false);
    }
  };

  const handleSuggestSubtasks = async () => {
    if (!selectedTask) return;
    setSuggestionLoading(true);
    setSuggestionError('');
    try {
      const res = await api.post(`/ai/tasks/${selectedTask.id}/subtask-suggestions`);
      setSubtaskSuggestions(res.data.suggestions);
      if (res.data.suggestions.length === 0) {
        setSuggestionError('AI không có đề xuất mới cho công việc này.');
      }
    } catch (err) {
      setSuggestionError(err.response?.data?.message || 'Không thể lấy gợi ý từ AI.');
    } finally {
      setSuggestionLoading(false);
    }
  };

  const handleAddSuggestedSubtask = async (title) => {
    try {
      await createSubtask(title);
      setSubtaskSuggestions(prev => prev.filter(s => s !== title));
    } catch (err) {
      notifyError(err, 'Không thể thêm công việc con.');
    }
  };

  const handleSuggestAssignees = async () => {
    if (!selectedTask) return;
    try {
      const res = await api.get(`/ai/tasks/${selectedTask.id}/assignee-suggestions`);
      setAssigneeSuggestions(res.data);
    } catch (err) {
      notifyError(err, 'Không thể lấy gợi ý người thực hiện.');
    }
  };

  const handleToggleSubtask = async (subTask) => {
    if (!selectedTask) return;
    try {
      const nextStatus = subTask.status === 4 ? 1 : 4;
      await api.patch(`/tasks/${subTask.id}/status`, { status: nextStatus });
      const refreshed = await api.get(`/tasks/${selectedTask.id}`);
      setSelectedTask(refreshed.data);
      setTasks(prev => prev.map(t => t.id === selectedTask.id ? refreshed.data : t));
    } catch (err) {
      notifyError(err, 'Không thể cập nhật công việc con.');
    }
  };

  const handleDeleteSubtask = async (subTask) => {
    if (!selectedTask) return;
    const accepted = await confirm({
      title: `Xóa việc con ${subTask.taskCode}?`,
      message: `"${subTask.title}" sẽ bị xóa khỏi công việc này.`,
      confirmLabel: 'Xóa việc con',
    });
    if (!accepted) return;
    try {
      await deleteIfExists(`/tasks/${subTask.id}`);
      const refreshed = await api.get(`/tasks/${selectedTask.id}`);
      setSelectedTask(refreshed.data);
      setTasks(prev => prev.map(t => t.id === selectedTask.id ? refreshed.data : t));
    } catch (err) {
      notifyError(err, 'Không thể xóa công việc con.');
    }
  };

  const handleAddComment = async (content, taskId) => {
    const typedText = commentText;
    const res = await api.post(`/tasks/${taskId}/comments`, { content });
    const appendComment = (task) => {
      const comments = task.comments || [];
      if (comments.some((c) => c.id === res.data.id)) return task;
      return { ...task, comments: [...comments, res.data] };
    };
    setTasks((prev) => prev.map((t) => (t.id === taskId ? appendComment(t) : t)));
    setSelectedTask((prev) => (prev && prev.id === taskId ? appendComment(prev) : prev));
    setCommentText((prev) => (prev === typedText ? '' : prev));
  };

  if (loading) {
    return <div className="loading-state">Đang tải dữ liệu dự án...</div>;
  }

  if (!project) {
    return (
      <div className="empty-state">
        <ErrorOutlineOutlinedIcon style={{ fontSize: 60, color: '#ef4444' }} />
        <h3>Không mở được dự án</h3>
        <p>{loadError}</p>
        <div className="empty-state-actions">
          <button type="button" className="btn-secondary" onClick={loadProject}>Thử lại</button>
          <Link to="/" className="btn-primary">Về danh sách dự án</Link>
        </div>
      </div>
    );
  }

  const { canManage, canEdit } = getProjectPermissions(project, currentUser);
  const assignableMembers = getAssignableMembers(project);

  return (
    <div>
      <Navbar />

      <div className="project-detail-layout">
        <div className="project-header">
          <div className="header-left">
            <Link to="/" className="btn-back">
              <ArrowBackIcon fontSize="small" />
              <span>Danh sách dự án</span>
            </Link>
            <div className="title-group">
              <span className="badge-code">{project.code}</span>
              <h2>{project.name}</h2>
              {healthOverview && (
                <span className={`health-badge rating-${healthOverview.suggestedRating}`}>
                  {healthOverview.suggestedRating === 1 ? (
                    <CheckCircleOutlineIcon style={{ fontSize: 15 }} />
                  ) : (
                    <WarningAmberOutlinedIcon style={{ fontSize: 15 }} />
                  )}
                  <span>{HEALTH_LABELS[healthOverview.suggestedRating]}</span>
                </span>
              )}
            </div>
            <p className="project-desc">{project.description}</p>
          </div>
          <div className="header-right header-actions">
            {signalRConnected === false && (
              <span className="offline-note" role="status">Mất kết nối, chưa nhận cập nhật mới</span>
            )}
            <button type="button" onClick={() => setShowMemberModal(true)} className="btn-secondary">
              <PeopleAltOutlinedIcon fontSize="small" />
              <span>Thành viên ({project.members.length})</span>
            </button>
            {canManage && (
              <button type="button" onClick={() => setShowSettingsModal(true)} className="btn-secondary">
                <SettingsOutlinedIcon fontSize="small" />
                <span>Cài đặt</span>
              </button>
            )}
            {canEdit && (
              <button type="button" onClick={() => setShowTaskModal(true)} className="btn-primary">
                <AddIcon fontSize="small" />
                <span>Thêm công việc</span>
              </button>
            )}
          </div>
        </div>

        <div className="tabs-bar">
          <button 
            className={`tab-btn ${activeTab === 'kanban' ? 'active' : ''}`}
            onClick={() => setActiveTab('kanban')}
          >
            <ViewKanbanOutlinedIcon fontSize="small" />
            <span>Bảng Kanban</span>
          </button>
          <button 
            className={`tab-btn ${activeTab === 'gantt' ? 'active' : ''}`}
            onClick={() => {
              setActiveTab('gantt');
              fetchScheduleData();
            }}
          >
            <AccountTreeOutlinedIcon fontSize="small" />
            <span>Tiến độ & đường găng (CPM)</span>
          </button>
          <button 
            className={`tab-btn ${activeTab === 'chat' ? 'active' : ''}`}
            onClick={() => setActiveTab('chat')}
          >
            <ForumOutlinedIcon fontSize="small" />
            <span>Trao đổi & trợ lý AI {chatMessages.length > 0 ? `(${chatMessages.length})` : ''}</span>
          </button>
          <button 
            className={`tab-btn ${activeTab === 'status-reports' ? 'active' : ''}`}
            onClick={() => setActiveTab('status-reports')}
          >
            <AssessmentOutlinedIcon fontSize="small" />
            <span>Báo cáo sức khỏe ({healthOverview?.reports?.length || 0})</span>
          </button>
          <button 
            className={`tab-btn ${activeTab === 'notes' ? 'active' : ''}`}
            onClick={() => setActiveTab('notes')}
          >
            <DescriptionOutlinedIcon fontSize="small" />
            <span>Biên bản cuộc họp ({notes.length})</span>
          </button>
          <button 
            className={`tab-btn ${activeTab === 'analytics' ? 'active' : ''}`}
            onClick={() => setActiveTab('analytics')}
          >
            <BarChartOutlinedIcon fontSize="small" />
            <span>Báo cáo phân bổ</span>
          </button>
        </div>

        {activeTab === 'kanban' && (
          <KanbanTab
            columns={COLUMNS}
            project={project}
            tasks={tasks}
            kanbanSearch={kanbanSearch}
            setKanbanSearch={setKanbanSearch}
            kanbanAssignee={kanbanAssignee}
            setKanbanAssignee={setKanbanAssignee}
            kanbanPriority={kanbanPriority}
            setKanbanPriority={setKanbanPriority}
            draggedTaskId={draggedTaskId}
            dragOverColId={dragOverColId}
            onDragStart={handleDragStart}
            onDragOver={handleDragOver}
            onDragLeave={handleDragLeave}
            onDrop={handleDrop}
            onOpenTaskDetail={handleOpenTaskDetail}
            onUpdateStatus={handleUpdateStatus}
            canEdit={canEdit}
            onOpenCreateTask={canEdit ? () => setShowTaskModal(true) : undefined}
          />
        )}

        {activeTab === 'status-reports' && (
          <HealthReportsTab
            healthOverview={healthOverview}
            healthLabels={HEALTH_LABELS}
            canEdit={canEdit}
            aiInsight={aiInsight}
            aiInsightLoading={aiInsightLoading}
            aiInsightError={aiInsightError}
            timeframeFilter={timeframeFilter}
            onOpenReportModal={handleOpenReportModal}
            onRequestInsight={handleRequestInsight}
            onTimeframeChange={handleTimeframeChange}
            onClearTimeframe={() => {
              timeframeRef.current = { startDate: '', endDate: '' };
              setTimeframeFilter(timeframeRef.current);
              fetchHealthOverview('', '');
            }}
            onDeleteReport={handleDeleteReport}
          />
        )}

        {activeTab === 'notes' && (
          <MeetingNotesTab
            notes={notes}
            canEdit={canEdit}
            onOpenNoteModal={() => setShowNoteModal(true)}
            onDeleteNote={handleDeleteNote}
          />
        )}

        {activeTab === 'chat' && (
          <ProjectChatTab
            currentUser={currentUser}
            chatLoading={chatLoading}
            chatMessages={chatMessages}
            aiThinking={aiThinking}
            chatBottomRef={chatBottomRef}
            chatInput={chatInput}
            setChatInput={setChatInput}
            chatSending={chatSending}
            onSendMessage={handleSendMessage}
          />
        )}

        {activeTab === 'gantt' && (
          <CpmGanttTab
            scheduleData={scheduleData}
            scheduleLoading={scheduleLoading}
            canEdit={canEdit}
            onOpenDependencyModal={() => {
              setDepError('');
              setShowDependencyModal(true);
            }}
            onDeleteDependency={handleDeleteDependency}
          />
        )}

        {activeTab === 'analytics' && (
          <AnalyticsAuditTab
            project={project}
            tasks={tasks}
            analytics={analytics}
            scheduleData={scheduleData}
            healthOverview={healthOverview}
            activities={activities}
          />
        )}
        {showReportModal && (
          <Modal label="Lập báo cáo trạng thái" onClose={() => setShowReportModal(false)}>
            <h2>Lập báo cáo trạng thái & sức khỏe dự án</h2>
            <p>Ghi nhận mức xanh, vàng, đỏ và lưu lại số liệu tiến độ tại thời điểm lập</p>

            {reportError && (
              <div className="alert-error">
                <ErrorOutlineOutlinedIcon fontSize="small" />
                <span>{reportError}</span>
              </div>
            )}

            <form onSubmit={handleCreateReport}>
              <div className="form-group">
                <label>Tiêu đề kỳ báo cáo *</label>
                <input
                  type="text"
                  data-autofocus
                  required
                  placeholder="Ví dụ: Báo cáo tiến độ Sprint 3 - Tuần 1 Tháng 11"
                  value={newReport.title}
                  onChange={(e) => setNewReport({ ...newReport, title: e.target.value })}
                />
              </div>

              <div className="form-row">
                <div className="form-group">
                  <label>Từ ngày *</label>
                  <input
                    type="date"
                    required
                    value={newReport.reportStartDate}
                    onChange={(e) => {
                      setNeedsOutOfRangeConfirm(false);
                      setReportError('');
                      setNewReport({ ...newReport, reportStartDate: e.target.value });
                    }}
                  />
                </div>
                <div className="form-group">
                  <label>Đến ngày *</label>
                  <input
                    type="date"
                    required
                    value={newReport.reportEndDate}
                    onChange={(e) => {
                      setNeedsOutOfRangeConfirm(false);
                      setReportError('');
                      setNewReport({ ...newReport, reportEndDate: e.target.value });
                    }}
                  />
                </div>
              </div>

              <div className="form-group">
                <label>Đánh giá sức khỏe dự án</label>
                <select
                  value={newReport.healthRating}
                  onChange={(e) => setNewReport({ ...newReport, healthRating: parseInt(e.target.value) })}
                >
                  <option value={1}>Xanh - Đúng tiến độ</option>
                  <option value={2}>Vàng - Có rủi ro cần lưu ý</option>
                  <option value={3}>Đỏ - Chậm tiến độ / Nguy cấp</option>
                </select>
              </div>

              <div className="form-group">
                <label>Kết quả đạt được trong kỳ *</label>
                <textarea
                  rows={3}
                  required
                  placeholder="Các hạng mục, tính năng hoặc mục tiêu đã hoàn thành..."
                  value={newReport.keyAccomplishments}
                  onChange={(e) => setNewReport({ ...newReport, keyAccomplishments: e.target.value })}
                />
              </div>

              <div className="form-group">
                <label>Kế hoạch trọng tâm kỳ tiếp theo</label>
                <textarea
                  rows={2}
                  placeholder="Các đầu việc ưu tiên triển khai trong tuần tới..."
                  value={newReport.upcomingPlan}
                  onChange={(e) => setNewReport({ ...newReport, upcomingPlan: e.target.value })}
                />
              </div>

              <div className="form-group">
                <label>Rủi ro & Vướng mắc</label>
                <textarea
                  rows={2}
                  placeholder="Các vấn đề kỹ thuật, nhân sự hoặc phụ thuộc cần hỗ trợ..."
                  value={newReport.risksAndBlockers}
                  onChange={(e) => setNewReport({ ...newReport, risksAndBlockers: e.target.value })}
                />
              </div>

              <div className="modal-actions">
                <button type="button" onClick={() => setShowReportModal(false)} className="btn-secondary">Hủy</button>
                <button type="submit" className="btn-primary">
                  {needsOutOfRangeConfirm ? 'Xác nhận lưu (bỏ qua cảnh báo)' : 'Lưu báo cáo'}
                </button>
              </div>
            </form>
          </Modal>
        )}

        {showMemberModal && (
          <ProjectMembersModal
            project={project}
            canManage={canManage}
            onClose={() => setShowMemberModal(false)}
            onChanged={loadProject}
          />
        )}

        {showDependencyModal && (
          <Modal label="Thêm ràng buộc công việc" onClose={() => setShowDependencyModal(false)}>
            <h2>Thêm ràng buộc thứ tự công việc</h2>
            <p>Thiết lập quan hệ Finish-to-Start (FS) nhằm tự động cập nhật tiến độ và đường găng (CPM).</p>

            {depError && (
              <div className="alert-error">
                <ErrorOutlineOutlinedIcon fontSize="small" />
                <span>{depError}</span>
              </div>
            )}

            <form onSubmit={handleAddDependency}>
              <div className="form-group">
                <label>Công việc đi trước *</label>
                <select
                  required
                  value={newDep.predecessorTaskId}
                  onChange={(e) => setNewDep({ ...newDep, predecessorTaskId: e.target.value })}
                >
                  <option value="">-- Chọn công việc đi trước --</option>
                  {tasks.map((t) => (
                    <option key={t.id} value={t.id}>
                      {t.taskCode}: {t.title}
                    </option>
                  ))}
                </select>
              </div>

              <div className="form-group">
                <label>Công việc đi sau *</label>
                <select
                  required
                  value={newDep.successorTaskId}
                  onChange={(e) => setNewDep({ ...newDep, successorTaskId: e.target.value })}
                >
                  <option value="">-- Chọn công việc đi sau --</option>
                  {tasks
                    .filter((t) => t.id !== newDep.predecessorTaskId)
                    .map((t) => (
                      <option key={t.id} value={t.id}>
                        {t.taskCode}: {t.title}
                      </option>
                    ))}
                </select>
              </div>

              <div className="form-group">
                <label>Độ trễ cách ngày</label>
                <input
                  type="number"
                  min="0"
                  max="180"
                  value={newDep.lagDays}
                  onChange={(e) => setNewDep({ ...newDep, lagDays: e.target.value })}
                  placeholder="Mặc định 0 ngày (bắt đầu ngay sau khi việc trước xong)"
                />
              </div>

              <div className="modal-actions">
                <button
                  type="button"
                  onClick={() => {
                    setDepError('');
                    setShowDependencyModal(false);
                  }}
                  className="btn-secondary"
                >
                  Hủy bỏ
                </button>
                <button type="submit" className="btn-primary">
                  Xác nhận liên kết
                </button>
              </div>
            </form>
          </Modal>
        )}

        {showTaskModal && (
          <Modal label="Tạo công việc mới" onClose={() => setShowTaskModal(false)}>
            <h2>Tạo công việc mới</h2>
            <form onSubmit={handleCreateTask}>
              <div className="form-group">
                <label>Tiêu đề công việc *</label>
                <input 
                  type="text" 
                  data-autofocus
                  required 
                  placeholder="Ví dụ: Thiết kế giao diện đăng nhập"
                  value={newTask.title}
                  onChange={(e) => setNewTask({ ...newTask, title: e.target.value })}
                />
              </div>

              <div className="form-group">
                <label>Người thực hiện</label>
                <AssigneeSelect
                  members={assignableMembers}
                  value={newTask.assigneeId || ''}
                  onChange={(val) => setNewTask({ ...newTask, assigneeId: val })}
                  placeholder="-- Chưa chỉ định --"
                />
              </div>

              <div className="form-group">
                <label>Mô tả chi tiết</label>
                <textarea 
                  rows={3} 
                  placeholder="Chi tiết yêu cầu công việc..."
                  value={newTask.description}
                  onChange={(e) => setNewTask({ ...newTask, description: e.target.value })}
                />
              </div>

              <div className="form-row">
                <div className="form-group">
                  <label>Độ ưu tiên</label>
                  <select 
                    value={newTask.priority} 
                    onChange={(e) => setNewTask({ ...newTask, priority: e.target.value })}
                  >
                    <option value={1}>Thấp</option>
                    <option value={2}>Trung bình</option>
                    <option value={3}>Cao</option>
                    <option value={4}>Khẩn cấp</option>
                  </select>
                </div>
                <div className="form-group">
                  <label>Hạn hoàn thành</label>
                  <input 
                    type="date" 
                    value={newTask.dueDate}
                    onChange={(e) => setNewTask({ ...newTask, dueDate: e.target.value })}
                  />
                </div>
              </div>

              <div className="form-group">
                <label>Số giờ ước lượng</label>
                <input
                  type="number"
                  min="0"
                  step="0.5"
                  placeholder="Ví dụ: 8"
                  value={newTask.estimatedHours}
                  onChange={(e) => setNewTask({ ...newTask, estimatedHours: e.target.value })}
                />
              </div>

              <div className="modal-actions">
                <button type="button" onClick={() => setShowTaskModal(false)} className="btn-secondary">Hủy</button>
                <button type="submit" className="btn-primary" disabled={creatingTask}>{creatingTask ? 'Đang tạo...' : 'Tạo công việc'}</button>
              </div>
            </form>
          </Modal>
        )}

        {showNoteModal && (
          <Modal label="Ghi biên bản cuộc họp" onClose={() => setShowNoteModal(false)}>
            <h2>Ghi biên bản cuộc họp</h2>
            <p>Lưu lại nội dung trao đổi, kết luận và phân công sau buổi họp</p>

            <form onSubmit={handleCreateNote}>
              <div className="form-group">
                <label>Chủ đề cuộc họp *</label>
                <input 
                  type="text" 
                  data-autofocus
                  required 
                  placeholder="Ví dụ: Họp Sprint Review tuần 42"
                  value={newNote.title}
                  onChange={(e) => setNewNote({ ...newNote, title: e.target.value })}
                />
              </div>

              <div className="form-row">
                <div className="form-group">
                  <label>Ngày họp</label>
                  <input 
                    type="date" 
                    required
                    value={newNote.meetingDate}
                    onChange={(e) => setNewNote({ ...newNote, meetingDate: e.target.value })}
                  />
                </div>
                <div className="form-group">
                  <label>Người tham dự</label>
                  <input 
                    type="text" 
                    placeholder="Tiến, Minh, Hương..."
                    value={newNote.attendees}
                    onChange={(e) => setNewNote({ ...newNote, attendees: e.target.value })}
                  />
                </div>
              </div>

              <div className="form-group">
                <label>Nội dung thảo luận & Quyết định *</label>
                <textarea 
                  rows={4} 
                  required
                  placeholder="Tóm tắt các vấn đề đã bàn bạc và thống nhất..."
                  value={newNote.content}
                  onChange={(e) => setNewNote({ ...newNote, content: e.target.value })}
                />
              </div>

              <div className="form-group">
                <label>Hạng mục hành động</label>
                <textarea 
                  rows={2} 
                  placeholder="Ai làm gì, deadline khi nào..."
                  value={newNote.actionItems}
                  onChange={(e) => setNewNote({ ...newNote, actionItems: e.target.value })}
                />
              </div>

              <div className="modal-actions">
                <button type="button" onClick={() => setShowNoteModal(false)} className="btn-secondary">Hủy</button>
                <button type="submit" className="btn-primary">Lưu biên bản</button>
              </div>
            </form>
          </Modal>
        )}

        {showSettingsModal && (
          <ProjectSettingsModal
            project={project}
            onClose={() => setShowSettingsModal(false)}
            onSaveProject={async (payload) => {
              await api.put(`/projects/${id}`, payload);
              await loadProject();
            }}
            onDeleteProject={async () => {
              await api.delete(`/projects/${id}`);
              navigate('/');
            }}
          />
        )}

        {selectedTask && (
          <TaskDetailModal
            key={selectedTask.id}
            selectedTask={selectedTask}
            canEdit={canEdit}
            project={project}
            columns={COLUMNS}
            taskEditForm={taskEditForm}
            setTaskEditForm={setTaskEditForm}
            assigneeSuggestions={assigneeSuggestions}
            newSubtaskTitle={newSubtaskTitle}
            setNewSubtaskTitle={setNewSubtaskTitle}
            suggestionLoading={suggestionLoading}
            suggestionError={suggestionError}
            subtaskSuggestions={subtaskSuggestions}
            commentText={commentText}
            setCommentText={setCommentText}
            onClose={() => {
              selectedTaskRef.current = null;
              setSelectedTask(null);
            }}
            onDeleteTask={handleDeleteTask}
            onPatchTask={handlePatchTask}
            onSuggestAssignees={handleSuggestAssignees}
            onToggleSubtask={handleToggleSubtask}
            onDeleteSubtask={handleDeleteSubtask}
            onAddSubtask={handleAddSubtask}
            onSuggestSubtasks={handleSuggestSubtasks}
            onAddSuggestedSubtask={handleAddSuggestedSubtask}
            onAddComment={handleAddComment}
          />
        )}
      </div>
    </div>
  );
}
