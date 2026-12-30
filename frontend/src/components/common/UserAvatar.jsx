import React, { useState } from 'react';

const AVATAR_COLORS = ['#1d4ed8', '#0e7490', '#475569', '#047857', '#b45309', '#be123c'];

function getInitials(name) {
  const cleaned = (name || '').trim();
  if (!cleaned) return 'U';
  const parts = cleaned.split(/\s+/);
  if (parts.length === 1) return parts[0].charAt(0).toUpperCase();
  return (parts[0].charAt(0) + parts[parts.length - 1].charAt(0)).toUpperCase();
}

function getColor(seed) {
  const text = (seed || 'user').toLowerCase();
  let hash = 0;
  for (let i = 0; i < text.length; i += 1) {
    hash = (hash * 31 + text.charCodeAt(i)) % 997;
  }
  return AVATAR_COLORS[Math.abs(hash) % AVATAR_COLORS.length];
}

export default function UserAvatar({ name, email, avatarUrl, size = 'md', className = '' }) {
  const [failedUrl, setFailedUrl] = useState(null);
  const showImage = Boolean(avatarUrl) && failedUrl !== avatarUrl;

  return (
    <span
      className={`epms-avatar epms-avatar-${size} ${className}`.trim()}
      style={showImage ? undefined : { background: getColor(name || email) }}
      title={name || email || ''}
    >
      {showImage ? (
        <img
          src={avatarUrl}
          alt={name || 'Avatar'}
          onError={() => setFailedUrl(avatarUrl)}
        />
      ) : (
        <span className="epms-avatar-initials">{getInitials(name || email)}</span>
      )}
    </span>
  );
}

