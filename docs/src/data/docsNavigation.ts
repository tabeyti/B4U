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
      { title: 'Reviewer Guide', slug: 'reviewer-guide' },
      { title: 'Quick Start', slug: 'quick-start' },
      { title: 'B4U vs P4V', slug: 'b4u-vs-p4v' },
      { title: 'Core Concepts', slug: 'core-concepts' },
      { title: 'Testing For Reviewers', slug: 'testing-for-reviewers' },
    ],
  },
  {
    title: 'Tools',
    items: [
      { title: 'Overview', slug: 'tools' },
      { title: 'Tools Overview', slug: 'tools/tools' },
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
      { title: 'Branches', slug: 'tools/branches' },
      { title: 'Revision Graph', slug: 'tools/revision-graph' },
    ],
  },
  {
    title: 'Features',
    items: [
      { title: 'Overview', slug: 'features' },
      { title: 'Authentication', slug: 'features/authentication' },
      { title: 'Change Groups', slug: 'features/change-groups' },
      { title: 'Context Menus', slug: 'features/context-menus' },
      { title: 'Dialog System', slug: 'features/dialog-system' },
      { title: 'Layouts', slug: 'features/layouts' },
      { title: 'Native Notifications', slug: 'features/native-notifications' },
      { title: 'Onboarding', slug: 'features/onboarding' },
      { title: 'Reconcile Offline Work', slug: 'features/reconcile' },
      { title: 'External Tools', slug: 'features/external-tools' },
      { title: 'Swarm Integration', slug: 'features/swarm' },
      { title: 'Syncing', slug: 'features/syncing' },
      { title: 'Tool Settings', slug: 'features/tool-settings' },
      { title: 'Top-Bar Animation', slug: 'features/top-bar-animation' },
    ],
  },
  {
    title: 'Workflows',
    items: [
      { title: 'Overview', slug: 'workflows' },
      { title: 'Daily Perforce Workflow', slug: 'workflows/daily-perforce' },
      { title: 'Reviewing Code', slug: 'workflows/code-review' },
      { title: 'Resolving Conflicts', slug: 'workflows/resolve-conflicts' },
      { title: 'Working Across Branches', slug: 'workflows/branching' },
      { title: 'Troubleshooting Commands', slug: 'workflows/troubleshooting' },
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
  {
    title: 'Internal Reference',
    items: [
      { title: 'Architecture', slug: 'architecture' },
      { title: 'Adding a Tool', slug: 'development/adding-a-tool' },
      { title: 'Tool Preferences', slug: 'development/tool-preferences' },
      { title: 'Adding a Service', slug: 'development/adding-a-service' },
      { title: 'Adding a Dialog', slug: 'development/adding-a-dialog' },
      { title: 'Perforce API', slug: 'development/perforce-api' },
      { title: 'Testing', slug: 'development/testing' },
      { title: 'Build and Run', slug: 'development/build-and-run-from-source' },
      { title: 'Technical Design', slug: 'design/technical-design' },
      { title: 'Dependency Map', slug: 'dependency-map' },
    ],
  },
];
