import { accountApi } from '../api/accountApi.js';
import { authService } from './authService.js';

export const accountService = {
  async requireAccess({ create = false } = {}) {
    const session = await authService.getSession();
    if (!session || session.loginType !== 'STAFF' || !['Administrator', 'Dispatcher', 'MapModerator'].includes(session.role)
        || (create && session.role !== 'Administrator')) {
      const error = new Error('You do not have permission to manage these accounts.');
      error.status = session ? 403 : 401;
      throw error;
    }
    return session;
  },
  async promoteToSupporter(code) {
    await this.requireAccess({ create: true });
    const response = await accountApi.promoteToSupporter(code);
    if (response?.success !== true || response.data?.role !== 'Supporter')
      throw new Error(response?.message || 'Could not promote this account.');
    return response.data;
  },
  async fetchAccounts(type, filters = {}, options = {}) {
    const response = await accountApi.getAccounts(type, filters, options);
    const result = response?.data;
    if (!response?.success || !Array.isArray(result?.items) || !Number.isInteger(result.totalCount)) throw new Error('Invalid account list response.');
    return result;
  },
  async getAccountDetail(id, type) {
    try {
      const response = await accountApi.getAccountDetail(id, type);
      if (response && response.success) {
        return response.data;
      }
      throw new Error(response.message || 'Failed to fetch account detail');
    } catch (error) {
      console.error('Error in getAccountDetail:', error);
      throw error;
    }
  },
  async updateAccountBasicInfo(code, type, data) {
    try {
      const response = await accountApi.updateAccountBasicInfo(code, type, data);
      return response && response.success;
    } catch (error) {
      console.error('Error in updateAccountBasicInfo:', error);
      throw error;
    }
  },
  async updateAccountStatus(code, type, status) {
    try {
      const response = await accountApi.updateAccountStatus(code, type, { status });
      return response && response.success;
    } catch (error) {
      console.error('Error in updateAccountStatus:', error);
      throw error;
    }
  },
  async createAccount(data) {
    try {
      const response = await accountApi.createAccount(data);
      if (response && response.success) {
        return response.data;
      }
      throw new Error(response.message || 'Failed to create account');
    } catch (error) {
      console.error('Error in createAccount:', error);
      throw error;
    }
  }
};
