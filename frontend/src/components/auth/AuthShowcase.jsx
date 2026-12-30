import React from 'react';

const TASKS = [
  { name: 'Khảo sát', start: 0, days: 2, critical: true },
  { name: 'Thiết kế dữ liệu', start: 2, days: 3, critical: true },
  { name: 'Viết tài liệu', start: 2, days: 2, critical: false },
  { name: 'Lập trình', start: 5, days: 4, critical: true },
  { name: 'Nghiệm thu', start: 9, days: 2, critical: true },
];
const TOTAL_DAYS = 11;

export default function AuthShowcase({ title, description }) {
  return (
    <aside className="auth-showcase">
      <div className="showcase-brand">EPMS</div>
      <div className="showcase-body">
        <h1>{title}</h1>
        <p>{description}</p>
        <div className="showcase-gantt" role="img" aria-label="Minh họa biểu đồ tiến độ: bốn việc nối tiếp nhau tạo thành đường găng dài 11 ngày, việc viết tài liệu được trễ 5 ngày.">
          {TASKS.map((task) => (
            <div className="showcase-row" key={task.name}>
              <span className="showcase-task">{task.name}</span>
              <span className="showcase-lane">
                <span
                  className={`showcase-bar ${task.critical ? 'is-critical' : ''}`}
                  style={{
                    left: `${(task.start / TOTAL_DAYS) * 100}%`,
                    width: `${(task.days / TOTAL_DAYS) * 100}%`,
                  }}
                >
                  {task.days} ngày
                </span>
              </span>
            </div>
          ))}
        </div>
        <p className="showcase-caption">Thanh trắng là đường găng: trễ một ngày ở đây là cả dự án trễ một ngày.</p>
      </div>
    </aside>
  );
}
