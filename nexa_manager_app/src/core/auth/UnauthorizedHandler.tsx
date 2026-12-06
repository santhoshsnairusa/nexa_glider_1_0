import { useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { container } from '../di/container';

export function UnauthorizedHandler() {
  const navigate = useNavigate();

  useEffect(() => {
    const handleUnauthorized = () => {
      container.tokens.clear();
      navigate('/login', { replace: true });
    };
    window.addEventListener('nexa:unauthorized', handleUnauthorized);
    return () => window.removeEventListener('nexa:unauthorized', handleUnauthorized);
  }, [navigate]);

  return null;
}
