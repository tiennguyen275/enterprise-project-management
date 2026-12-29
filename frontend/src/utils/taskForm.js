export function toTaskForm(task) {
  return {
    title: task.title || '',
    description: task.description || '',
    status: task.status || 1,
    priority: task.priority || 2,
    dueDate: task.dueDate ? task.dueDate.substring(0, 10) : '',
    estimatedHours: task.estimatedHours ?? '',
    actualHours: task.actualHours ?? '',
    assigneeId: task.assigneeId || '',
  };
}

export function normalizeHours(val) {
  if (val === '' || val === null || val === undefined) return null;
  const parsed = parseFloat(val);
  return Number.isNaN(parsed) ? null : parsed;
}

const HOUR_FIELDS = ['estimatedHours', 'actualHours'];

function isSameValue(field, a, b) {
  return HOUR_FIELDS.includes(field) ? normalizeHours(a) === normalizeHours(b) : a === b;
}

export function mergeTaskForm(form, previousTask, nextTask) {
  const before = toTaskForm(previousTask);
  const after = toTaskForm(nextTask);
  const merged = { ...form };
  Object.keys(after).forEach((key) => {
    if (isSameValue(key, form[key], before[key])) merged[key] = after[key];
  });
  return merged;
}
