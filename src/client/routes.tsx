import Layout from '@/components/Layout';
import { Response as ApiResponse } from '@/lib/api/response';
import { isAdministrator } from '@/lib/role';
import { createBrowserRouter, data, redirect } from 'react-router-dom';
import DashboardErrorBoundary from './error/DashboardErrorBoundary';
import RootErrorBoundary from './error/RootErrorBoundary';
import FourOhFour from './pages/404';
import Login from './pages/auth/login';
import Root from './Root';

const fourOhFourCatchall = {
  path: '*',
  Component: FourOhFour,
};

export async function dashboardLoader() {
  try {
    const res = await fetch('/api/server/settings/web');
    if (!res.ok) {
      return redirect('/auth/login');
    }

    return (await res.json()) as ApiResponse['/api/server/settings/web'];
  } catch (error) {
    const message = error instanceof Error ? `: ${error.message}` : '';
    throw data(`Failed to load settings${message}`, { status: 500 });
  }
}

export const router = createBrowserRouter([
  {
    Component: Root,
    path: '/',
    HydrateFallback: () => null,
    children: [
      {
        ErrorBoundary: RootErrorBoundary,
        children: [
          fourOhFourCatchall,
          {
            children: [
              { path: 'auth/login', Component: Login },
              { path: 'roadmap', lazy: () => import('./pages/roadmap') },
              { path: 'auth/register', lazy: () => import('./pages/auth/register') },
              {
                path: 'auth/setup',
                lazy: () => import('./pages/auth/setup'),
              },
              { path: 'auth/terms', lazy: () => import('./pages/auth/resil-info') },
              { path: 'auth/privacy', lazy: () => import('./pages/auth/resil-info') },
              { path: 'auth/contact', lazy: () => import('./pages/auth/resil-info') },
              { path: 'auth/image-guide', lazy: () => import('./pages/auth/image-guide') },
              { path: 'auth/tos', lazy: () => import('./pages/auth/tos') },
            ],
          },
          {
            path: '/devtools',
            Component: Layout,
            loader: dashboardLoader,
            children: [
              { index: true, lazy: () => import('./pages/devtools/index') },
              {
                loader: async () => {
                  const res = await fetch('/api/user');
                  if (!res.ok) return redirect('/auth/login');
                  const { user } = await res.json();
                  if (!isAdministrator(user.role)) return redirect('/dashboard');
                },
                children: [
                  { path: 'raids', lazy: () => import('./pages/devtools/raids') },
                  { path: 'cinematicstudio', lazy: () => import('./pages/devtools/cinematicstudio') },
                  { path: 'queststudio', lazy: () => import('./pages/devtools/queststudio') },
                  { path: 'npcstudio', lazy: () => import('./pages/devtools/npcstudio') },
                  { path: 'maps', lazy: () => import('./pages/devtools/maps') },
                ],
              },
            ],
          },
          {
            path: '/dashboard',
            Component: Layout,
            loader: dashboardLoader,
            children: [
              {
                ErrorBoundary: DashboardErrorBoundary,
                children: [
                  { path: 'raids', lazy: () => import('./pages/devtools/raids') },
                  { index: true, lazy: () => import('./pages/dashboard/index') },
                  { path: 'item-studio', lazy: () => import('./pages/dashboard/item-studio') },
                  { path: 'metrics', lazy: () => import('./pages/dashboard/metrics') },
                  { path: 'settings', lazy: () => import('./pages/dashboard/settings') },
                  ...['explore', 'favorites', 'organize'].map((path) => ({
                    path,
                    lazy: () => import('./pages/dashboard/gallery'),
                  })),
                  { path: 'files', lazy: () => import('./pages/dashboard/files') },
                  { path: 'folders/*', lazy: () => import('./pages/dashboard/folders') },
                  { path: 'urls', lazy: () => import('./pages/dashboard/urls') },
                  { path: 'upload/file', lazy: () => import('./pages/dashboard/upload/file') },
                  { path: 'image-optimizer', lazy: () => import('./pages/dashboard/image-optimizer') },
                  { path: 'upload/text', lazy: () => import('./pages/dashboard/upload/text') },

                  // admin routes
                  {
                    loader: async () => {
                      const res = await fetch('/api/user');
                      if (!res.ok) return redirect('/auth/login');

                      const { user } = await res.json();
                      if (!isAdministrator(user.role)) return redirect('/dashboard');
                    },
                    children: [
                      { path: 'admin', lazy: () => import('./pages/dashboard/admin/index') },
                      { path: 'admin/invites', lazy: () => import('./pages/dashboard/admin/invites') },
                      { path: 'admin/settings/*', lazy: () => import('./pages/dashboard/admin/settings') },
                      { path: 'admin/actions', lazy: () => import('./pages/dashboard/admin/actions') },
                      { path: 'admin/users', lazy: () => import('./pages/dashboard/admin/users') },
                      {
                        path: 'admin/users/:id/files',
                        lazy: () => import('./pages/dashboard/admin/users/[id]/files'),
                      },
                    ],
                  },
                ],
              },
            ],
          },
          {
            path: 'folder/:id',
            children: [
              {
                index: true,
                lazy: () => import('./pages/folder/[id]'),
              },
              {
                path: 'upload',
                lazy: () => import('./pages/folder/[id]/upload'),
              },
            ],
          },
        ],
      },
    ],
  },
]);
