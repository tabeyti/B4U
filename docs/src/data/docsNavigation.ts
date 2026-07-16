export interface DocsNavItem {
  title: string;
  slug: string;
}

export interface DocsNavSection {
  title: string;
  items: DocsNavItem[];
}

export const docsNavigation: DocsNavSection[] = [
  {
    title: 'Start Here',
    items: [
      { title: 'Overview', slug: '' },
      { title: 'Quick Start', slug: 'quick-start' },
      { title: 'B4U vs P4V', slug: 'b4u-vs-p4v' },
      { title: 'Core Concepts', slug: 'core-concepts' },
    ],
  },
  {
    title: 'Tools',
    items: [
      { title: 'Overview', slug: 'tools' },
      { title: 'Nav', slug: 'tools/nav' },
      { title: 'Pending', slug: 'tools/pending' },
      { title: 'History', slug: 'tools/history' },
      { title: 'Time-lapse', slug: 'tools/time-lapse' },
      { title: 'Diff', slug: 'tools/diff' },
      { title: 'Code Review', slug: 'tools/code-review' },
      { title: 'Command Log', slug: 'tools/command-log' },
      { title: 'Search', slug: 'tools/search' },
      { title: 'Resolve', slug: 'tools/resolve' },
      { title: 'Blame', slug: 'tools/blame' },
      { title: 'Change Details', slug: 'tools/change-details' },
      { title: 'Workspaces', slug: 'tools/workspaces' },
      { title: 'Users', slug: 'tools/users' },
      { title: 'Labels', slug: 'tools/labels' },
      { title: 'Bookmarks', slug: 'tools/bookmarks' },
      { title: 'Merge and Copy', slug: 'tools/merge-copy' },
      { title: 'Streams', slug: 'tools/streams' },
      { title: 'Revision Graph', slug: 'tools/revision-graph' },
    ],
  },
  {
    title: 'Features',
    items: [
      { title: 'Overview', slug: 'features' },
      { title: 'Authentication', slug: 'features/authentication' },
      { title: 'Change Groups', slug: 'features/change-groups' },
      { title: 'Change Undo', slug: 'features/change-undo' },
      { title: 'Context Menus', slug: 'features/context-menus' },
      { title: 'Drag and Drop', slug: 'features/drag-drop' },
      { title: 'Layouts', slug: 'features/layouts' },
      { title: 'Native Notifications', slug: 'features/native-notifications' },
      { title: 'Onboarding', slug: 'features/onboarding' },
      { title: 'Refresh', slug: 'features/refresh' },
      { title: 'Reconcile Offline Work', slug: 'features/reconcile' },
      { title: 'External Tools', slug: 'features/external-tools' },
      { title: 'Submit', slug: 'features/submit' },
      { title: 'Swarm Integration', slug: 'features/swarm' },
      { title: 'Syncing', slug: 'features/syncing' },
      { title: 'Tool Settings', slug: 'features/tool-settings' },
      { title: 'Shader Workbench', slug: 'features/shader-workbench' },
      { title: 'Shader Production Pipeline', slug: 'features/shader-pipeline' },
      { title: 'Top-Bar Animation', slug: 'features/top-bar-animation' },
      { title: 'User Icons', slug: 'features/user-icons' },
    ],
  },
  {
    title: 'Troubleshooting',
    items: [
      { title: 'Overview', slug: 'troubleshooting' },
      { title: 'Common Problems', slug: 'troubleshooting/common-problems' },
      { title: 'Perforce Connection Issues', slug: 'troubleshooting/perforce-connection' },
      { title: 'Swarm Issues', slug: 'troubleshooting/swarm' },
      { title: 'Logs and Diagnostics', slug: 'troubleshooting/logs' },
    ],
  },
];
