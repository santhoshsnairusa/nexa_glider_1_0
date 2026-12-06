import { Route, Routes } from 'react-router-dom';
import { HelpLayout } from './components/HelpLayout';
import { DashboardPage } from './features/pages/DashboardPage';
import { ModuleHelpPage } from './features/pages/ModuleHelpPage';
import { NotFoundHelpPage } from './features/pages/NotFoundHelpPage';
import { ProjectHelpPage } from './features/pages/ProjectHelpPage';
import { TopicHelpPage } from './features/pages/TopicHelpPage';

export default function App() {
  return (
    <Routes>
      <Route element={<HelpLayout />}>
        <Route path="/" element={<DashboardPage />} />
        <Route path="/help/:projectCode" element={<ProjectHelpPage />} />
        <Route path="/help/:projectCode/:moduleCode" element={<ModuleHelpPage />} />
        <Route path="/help/:projectCode/:moduleCode/:topicSlug" element={<TopicHelpPage />} />
        <Route path="*" element={<NotFoundHelpPage />} />
      </Route>
    </Routes>
  );
}
