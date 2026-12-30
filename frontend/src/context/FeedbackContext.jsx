import React, { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import Modal from '../components/common/Modal';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutlineOutlined';
import ErrorOutlineIcon from '@mui/icons-material/ErrorOutlineOutlined';
import CloseIcon from '@mui/icons-material/Close';

const FeedbackContext = createContext(null);

export const FeedbackProvider = ({ children }) => {
  const [toast, setToast] = useState(null);
  const [dialog, setDialog] = useState(null);
  const timerRef = useRef(null);

  useEffect(() => () => clearTimeout(timerRef.current), []);

  const notify = useCallback((type, text) => {
    clearTimeout(timerRef.current);
    setToast({ type, text });
    timerRef.current = setTimeout(() => setToast(null), type === 'error' ? 6000 : 3000);
  }, []);

  const notifyError = useCallback((err, fallback) => {
    notify('error', err?.response?.data?.message || fallback);
  }, [notify]);

  const confirm = useCallback((options) => new Promise((resolve) => {
    setDialog({ ...options, resolve });
  }), []);

  const closeDialog = (result) => {
    dialog.resolve(result);
    setDialog(null);
  };

  const value = useMemo(() => ({ notify, notifyError, confirm }), [notify, notifyError, confirm]);

  return (
    <FeedbackContext.Provider value={value}>
      {children}

      {dialog && (
        <Modal label={dialog.title} className="confirm-dialog" onClose={() => closeDialog(false)}>
          <h2>{dialog.title}</h2>
          <p>{dialog.message}</p>
          <div className="modal-actions">
            <button type="button" className="btn-secondary" data-autofocus onClick={() => closeDialog(false)}>
              Hủy
            </button>
            <button type="button" className="btn-danger" onClick={() => closeDialog(true)}>
              {dialog.confirmLabel}
            </button>
          </div>
        </Modal>
      )}

      <div className="app-toast-region" role="status" aria-live="polite">
        {toast && (
          <div className={`app-toast is-${toast.type}`}>
            {toast.type === 'error'
              ? <ErrorOutlineIcon style={{ fontSize: 18 }} />
              : <CheckCircleOutlineIcon style={{ fontSize: 18 }} />}
            <span>{toast.text}</span>
            <button type="button" aria-label="Đóng thông báo" onClick={() => setToast(null)}>
              <CloseIcon style={{ fontSize: 16 }} />
            </button>
          </div>
        )}
      </div>
    </FeedbackContext.Provider>
  );
};

// eslint-disable-next-line react-refresh/only-export-components
export const useFeedback = () => useContext(FeedbackContext);
