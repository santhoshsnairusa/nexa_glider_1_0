import { useEffect, useMemo, useRef, useState, type ComponentProps } from 'react';
import { useQueries, useQuery } from '@tanstack/react-query';
import { Autocomplete, Box, CircularProgress, IconButton, Stack, TextField, Tooltip, Typography } from '@mui/material';
import ChevronLeft from '@mui/icons-material/ChevronLeft';
import ChevronRight from '@mui/icons-material/ChevronRight';
import { container } from '../../core/di/container';
import { getSessionClaims } from '../../core/auth/sessionClaims';
import type { UserOption, UserSearchPage } from './userDirectoryService';

type SharedProps = {
  label: string;
  placeholder?: string;
  required?: boolean;
  disabled?: boolean;
  defaultCurrentUser?: boolean;
  searchUsers?: (query: string, page: number, pageSize: number) => Promise<UserSearchPage>;
  searchScopeKey?: string;
  initialUsers?: UserOption[];
  resolveMissingUsers?: boolean;
  allowEmptySearch?: boolean;
};

type UserSelectorProps = SharedProps & (
  | { mode: 'single'; value: string | null; onChange: (value: string | null) => void }
  | { mode: 'multiple'; value: string[]; onChange: (value: string[]) => void }
);

const pageSize = 25;

function displayName(user: UserOption): string {
  return user.displayName || [user.firstName, user.lastName].filter(Boolean).join(' ') || user.email || user.id;
}

export function UserSelector(props: UserSelectorProps) {
  const [input, setInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pickedUsers, setPickedUsers] = useState<Record<string, UserOption>>({});
  const defaultApplied = useRef(false);
  const userId = getSessionClaims().userId;
  const selectedIds = useMemo(
    () => (props.mode === 'multiple' ? props.value : props.value ? [props.value] : []),
    [props.mode, props.value],
  );
  const resolveMissing = props.resolveMissingUsers ?? true;
  const allowEmpty = props.allowEmptySearch ?? false;
  const scopeKey = props.searchScopeKey ?? 'directory';

  const currentUser = useQuery({
    queryKey: ['users', 'current', userId],
    queryFn: () => container.users.getCurrentUser(),
    enabled: Boolean(props.defaultCurrentUser && userId),
    staleTime: 60_000,
  });

  const results = useQuery({
    queryKey: ['users', 'search', scopeKey, userId, search, page],
    queryFn: () => (props.searchUsers
      ? props.searchUsers(search, page, pageSize)
      : container.users.searchUsers(search, page, pageSize)),
    enabled: Boolean(userId) && !props.disabled && (allowEmpty || search.length >= 2),
    staleTime: 30_000,
  });

  const knownUsers = useMemo(() => {
    const map: Record<string, UserOption> = { ...pickedUsers };
    for (const user of props.initialUsers ?? []) map[user.id] = user;
    if (currentUser.data) map[currentUser.data.id] = currentUser.data;
    for (const user of results.data?.items ?? []) map[user.id] = user;
    return map;
  }, [pickedUsers, props.initialUsers, currentUser.data, results.data?.items]);

  const selectedUsers = useQueries({
    queries: selectedIds.map((id) => ({
      queryKey: ['users', 'detail', userId, id],
      queryFn: () => container.users.getUser(id),
      enabled: resolveMissing && Boolean(userId) && !knownUsers[id] && !(props.defaultCurrentUser && id === userId),
      staleTime: 60_000,
      retry: false,
    })),
  });

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setSearch(input.trim());
      setPage(1);
    }, 300);
    return () => window.clearTimeout(timer);
  }, [input]);

  useEffect(() => {
    if (!props.defaultCurrentUser || defaultApplied.current || !currentUser.data) return;
    defaultApplied.current = true;
    if (props.mode === 'single' && !props.value) props.onChange(currentUser.data.id);
    if (props.mode === 'multiple' && !props.value.length) props.onChange([currentUser.data.id]);
  }, [currentUser.data, props]);

  const rememberUsers = (users: (UserOption | null | undefined)[]) => {
    const valid = users.filter((user): user is UserOption => Boolean(user));
    if (!valid.length) return;
    setPickedUsers((previous) => {
      const next = { ...previous };
      for (const user of valid) next[user.id] = user;
      return next;
    });
  };

  const selected = selectedIds.map((id, index) => knownUsers[id] ?? selectedUsers[index]?.data ?? { id, email: '', displayName: null });
  const options = [...new Map([...selected, ...(results.data?.items ?? [])].map((user) => [user.id, user])).values()];
  const error = currentUser.isError || results.isError || selectedUsers.some((user) => user.isError);
  const inputField = (params: Parameters<NonNullable<ComponentProps<typeof Autocomplete<UserOption, false, false, false>>['renderInput']>>[0]) => (
    <TextField
      {...params}
      label={props.label}
      placeholder={props.placeholder}
      required={props.required}
      error={error}
      helperText={error ? 'Unable to load users. Check your permissions and connection.' : undefined}
    />
  );

  return (
    <Box>
      {props.mode === 'single' ? (
        <Autocomplete<UserOption, false, false, false>
          disabled={props.disabled}
          options={options}
          value={selected[0] ?? null}
          onChange={(_, user) => {
            rememberUsers([user]);
            props.onChange(user?.id ?? null);
          }}
          onInputChange={(_, value, reason) => { if (reason === 'input' || reason === 'clear') setInput(value); }}
          getOptionLabel={displayName}
          isOptionEqualToValue={(option, value) => option.id === value.id}
          filterOptions={(items) => items}
          loading={results.isFetching || currentUser.isLoading}
          loadingText="Loading users..."
          noOptionsText="No users found"
          renderOption={(optionProps, user) => <li {...optionProps} key={user.id}><Stack><Typography variant="body2">{displayName(user)}</Typography><Typography variant="caption" color="text.secondary">{user.email}</Typography></Stack></li>}
          renderInput={inputField}
        />
      ) : (
        <Autocomplete<UserOption, true, false, false>
          multiple
          disabled={props.disabled}
          options={options}
          value={selected}
          onChange={(_, users) => {
            rememberUsers(users);
            props.onChange(users.map((user) => user.id));
          }}
          onInputChange={(_, value, reason) => { if (reason === 'input' || reason === 'clear') setInput(value); }}
          getOptionLabel={displayName}
          isOptionEqualToValue={(option, value) => option.id === value.id}
          filterOptions={(items) => items}
          loading={results.isFetching || currentUser.isLoading}
          loadingText="Loading users..."
          noOptionsText="No users found"
          renderOption={(optionProps, user) => <li {...optionProps} key={user.id}><Stack><Typography variant="body2">{displayName(user)}</Typography><Typography variant="caption" color="text.secondary">{user.email}</Typography></Stack></li>}
          renderInput={(params) => <TextField {...params} label={props.label} error={error} helperText={error ? 'Unable to load users. Check your permissions and connection.' : undefined} />}
        />
      )}
      {!props.disabled && results.isFetching && <CircularProgress size={16} aria-label="Loading users" />}
      {!props.disabled && results.data && results.data.totalCount > pageSize && (
        <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'flex-end' }}>
          <Typography variant="caption">Page {page}</Typography>
          <Tooltip title="Previous page"><span><IconButton aria-label="Previous user page" size="small" disabled={page <= 1} onClick={() => setPage((value) => value - 1)}><ChevronLeft /></IconButton></span></Tooltip>
          <Tooltip title="Next page"><span><IconButton aria-label="Next user page" size="small" disabled={page * pageSize >= results.data.totalCount} onClick={() => setPage((value) => value + 1)}><ChevronRight /></IconButton></span></Tooltip>
        </Stack>
      )}
    </Box>
  );
}
