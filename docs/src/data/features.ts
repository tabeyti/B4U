export const features = [
  {
    key: 'code-editor',
    eyebrow: 'Code-Editor',
    title: 'Finally, right?!',
    mediaType: 'video',
    src: 'media/main/code-editor.mp4',
    caption: 'An actual <span class="syntax-highlighted">SYNTAX HIGHLIGHTED</span> editor surface for all tools display source.',
    active: true,
  },
  {
    key: 'review',
    eyebrow: 'Code-Review',
    title: 'Lives in-client',
    mediaType: 'video',
    src: 'media/main/code-review.mp4',
    caption: 'Swarm reviews, votes, comments, and file discussion stay in the same workspace.',
  },
  {
    key: 'revert',
    eyebrow: 'Revert',
    title: 'Lines, not files',
    mediaType: 'video',
    src: 'media/main/chunk-revert.mp4',
    caption: 'Opened-file diffs can revert selected lines and hunks back to the base revision without leaving the client.',
  },
  {
    key: 'dock',
    eyebrow: 'Docking',
    title: '...',
    mediaType: 'video',
    src: 'media/main/docking-nav.mp4',
    caption: 'Every tool is dockable and quickly reachable.',
  },
  {
    key: 'customization',
    eyebrow: 'Themes',
    title: 'Pick a mood',
    mediaType: 'themeReveal',
    caption: 'Light, Dark, Aquatic, Dusk, and NightSky themes reshape the whole client without leaving your workspace.',
    themes: [
      {
        name: 'Light',
        src: 'media/main/themes-light.png',
        tint: '#7aaeff',
      },
      {
        name: 'Dark',
        src: 'media/main/themes-dark.png',
        tint: '#7b5cff',
      },
      {
        name: 'Aquatic',
        src: 'media/main/themes-aquatic.png',
        tint: '#4fb3d1',
      },
      {
        name: 'Dusk',
        src: 'media/main/themes-dusk.png',
        tint: '#a06fc5',
      },
      {
        name: 'NightSky',
        src: 'media/main/themes-night.png',
        tint: '#4f7ccc',
      },
    ],
  },
];
