import { Injectable, inject } from '@angular/core';
import { HttpParams } from '@angular/common/http';
import { ApiHttpClient } from '../../core/api-http.client';

const API = '/api/v1/admin/community';

export interface CommunityAdminSettings {
  enabled: boolean;
  maxMembers: number;
  maxGroups: number;
}

export type CommunityReason = 'offensive_name' | 'harassment' | 'spam' | 'impersonation' | 'other';
export type CommunityResolution = 'dismiss' | 'close_group' | 'remove_member' | 'suspend_member';

/** What a report holds, and nothing else: no e-mail, account id or training data. */
export interface CommunityReportItem {
  id: string;
  createdAt: string;
  reason: CommunityReason;
  groupName: string;
  alias: string | null;
  aboutMember: boolean;
  groupExists: boolean;
  resolvedAt: string | null;
  resolution: CommunityResolution | null;
}

@Injectable({ providedIn: 'root' })
export class CommunityAdminApi {
  private readonly http = inject(ApiHttpClient);

  settings(): Promise<CommunityAdminSettings> {
    return this.http.get<CommunityAdminSettings>(`${API}/settings`);
  }

  saveSettings(settings: CommunityAdminSettings): Promise<void> {
    return this.http.put<void>(`${API}/settings`, settings);
  }

  reports(resolved: boolean): Promise<CommunityReportItem[]> {
    return this.http.get<CommunityReportItem[]>(`${API}/reports`, { params: new HttpParams().set('resolved', resolved) });
  }

  resolve(id: string, action: CommunityResolution): Promise<void> {
    return this.http.post<void>(`${API}/reports/${id}/resolve`, { action });
  }
}
