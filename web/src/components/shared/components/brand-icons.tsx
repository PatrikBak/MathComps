import { createLucideIcon, type IconNode } from 'lucide-react'

/**
 * Brand logos in lucide's outline style.
 *
 * Each is built with {@link createLucideIcon} from permissively licensed outline paths drawn on lucide's
 * grid, so they are genuine {@link import('lucide-react').LucideIcon} values: identical sizing, stroke
 * and a11y behavior to every other lucide icon, and assignable wherever a `LucideIcon` is expected.
 */

// GitHub outline path nodes
const githubIconNode: IconNode = [
  [
    'path',
    {
      d: 'M15 22v-4a4.8 4.8 0 0 0-1-3.5c3 0 6-2 6-5.5.08-1.25-.27-2.48-1-3.5.28-1.15.28-2.35 0-3.5 0 0-1 0-3 1.5-2.64-.5-5.36-.5-8 0C6 2 5 2 5 2c-.3 1.15-.3 2.35 0 3.5A5.403 5.403 0 0 0 4 9c0 3.5 3 5.5 6 5.5-.39.49-.68 1.05-.85 1.65-.17.6-.22 1.23-.15 1.85v4',
      key: 'github-body',
    },
  ],
  ['path', { d: 'M9 18c-4.51 2-5-2-7-2', key: 'github-tail' }],
]

// LinkedIn outline path nodes
const linkedinIconNode: IconNode = [
  [
    'path',
    {
      d: 'M16 8a6 6 0 0 1 6 6v7h-4v-7a2 2 0 0 0-2-2 2 2 0 0 0-2 2v7h-4v-7a6 6 0 0 1 6-6z',
      key: 'linkedin-arm',
    },
  ],
  ['rect', { width: '4', height: '12', x: '2', y: '9', key: 'linkedin-bar' }],
  ['circle', { cx: '4', cy: '4', r: '2', key: 'linkedin-dot' }],
]

// Discord outline path nodes, from Tabler Icons (MIT)
const discordIconNode: IconNode = [
  ['path', { d: 'M8 12a1 1 0 1 0 2 0a1 1 0 0 0 -2 0', key: 'discord-left-eye' }],
  ['path', { d: 'M14 12a1 1 0 1 0 2 0a1 1 0 0 0 -2 0', key: 'discord-right-eye' }],
  [
    'path',
    {
      d: 'M15.5 17c0 1 1.5 3 2 3c1.5 0 2.833 -1.667 3.5 -3c.667 -1.667 .5 -5.833 -1.5 -11.5c-1.457 -1.015 -3 -1.34 -4.5 -1.5l-.972 1.923a11.913 11.913 0 0 0 -4.053 0l-.975 -1.923c-1.5 .16 -3.043 .485 -4.5 1.5c-2 5.667 -2.167 9.833 -1.5 11.5c.667 1.333 2 3 3.5 3c.5 0 2 -2 2 -3',
      key: 'discord-head',
    },
  ],
  ['path', { d: 'M7 16.5c3.5 1 6.5 1 10 0', key: 'discord-mouth' }],
]

/** GitHub logo in lucide's outline style. */
export const GithubIcon = createLucideIcon('github', githubIconNode)

/** LinkedIn logo in lucide's outline style. */
export const LinkedinIcon = createLucideIcon('linkedin', linkedinIconNode)

/** Discord logo in lucide's outline style. */
export const DiscordIcon = createLucideIcon('discord', discordIconNode)
