import { toHttpParams } from './http-params';

describe('toHttpParams', () => {
  it('leaves out null, undefined and empty values', () => {
    const params = toHttpParams({ search: '', policyId: null, page: undefined, pageSize: 25 });
    expect(params.toString()).toBe('pageSize=25');
  });

  it('repeats a parameter for each array item, as ASP.NET Core binds lists', () => {
    const params = toHttpParams({ status: ['Draft', 'Open'] });
    expect(params.toString()).toBe('status=Draft&status=Open');
  });

  it('keeps zero and false', () => {
    const params = toHttpParams({ page: 0, flag: false });
    expect(params.toString()).toBe('page=0&flag=false');
  });
});
