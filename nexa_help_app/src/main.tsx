import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import App from './App';
import { defaultHelpContainer, HelpServicesContext } from './core/di/container';
import './index.css';

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <HelpServicesContext.Provider value={defaultHelpContainer}>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </HelpServicesContext.Provider>
  </StrictMode>,
);
