import { apiClient } from './apiClient.js';

export const accountApi = {
  getAccounts: (type = 'user', role = '', status = '', search = '', ekyc = '') => {
    let url = `/account?type=${type}`;
    const filterParts = [];

    if (role) {
      filterParts.push(`Role eq '${role}'`);
    }
    if (status) {
      filterParts.push(`Status eq '${status}'`);
    } else {
      filterParts.push(`Status ne 'deleted'`);
    }
    if (ekyc !== '') {
      filterParts.push(`HasEkyc eq ${ekyc}`);
    }
    if (search) {
      const searchLower = search.toLowerCase();
      // OData contains on multiple fields
      filterParts.push(`(contains(tolower(FullName), '${searchLower}') or contains(tolower(Email), '${searchLower}') or contains(tolower(Code), '${searchLower}'))`);
    }

    if (filterParts.length > 0) {
      const filterQuery = filterParts.join(' and ');
      // encode filter query
      url += `&$filter=${encodeURIComponent(filterQuery)}`;
    }

    return apiClient.get(url);
  },
  getAccountDetail: (id, type = 'user') => {
    return apiClient.get(`/account/${id}?type=${type}`);
  },
  updateAccountBasicInfo: (code, type, data) => {
    return apiClient.put(`/account/${code}/basic-info?type=${type}`, data);
  },
  updateAccountStatus: (code, type, data) => {
    return apiClient.put(`/account/${code}/status?type=${type}`, data);
  },
  updateCredibilityScore: (code, data) => {
    return apiClient.put(`/account/${code}/credibility-score`, data);
  },
  createAccount: (data) => {
    return apiClient.post(`/account`, data);
  }
};
